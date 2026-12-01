using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace IsoRim
{
    // Ropes in the 3D view: an animal led on a rope (to a pen, to a forming caravan) or tied at a caravan packing spot.
    //
    // The game draws a rope in Pawn_RopeTracker.RopingDraw, for the pawn on the rope (the ropee), as one flat line on the
    // ground: GenDraw.DrawLineBetween(ropee.DrawPos.Yto0(), ropedTo.CenterVector3.Yto0() [+ its packing spot offset],
    // AltitudeLayer.PawnRope, RopeLineMat). In the 3D view that line lies under the figures. Here the call is replaced (the
    // RopingDraw transpiler) by DrawLine, which gets everything the game passes: both ends, the material and the width. With
    // the 3D view off, or when neither end is raised, it calls the game's own line with exactly those arguments; otherwise
    // the same rope (the game's material, colour and width) is drawn as one straight strip in the air between the two
    // attachment points, turned to face the camera (View3D.FacingStrip, as raised beams).
    //
    // THE attachment rule (this class only; the drawers hand over how they posed the figure, Note*):
    //   - an animal drawn as a model: the front of its trunk at the trunk's middle height (OnAnimal: ModelDef.bodyHalfLength
    //     ahead of and ModelDef.bodyCentre over its origin; a model without body values, from its own bounds), through its
    //     pose and size as drawn (Animals.Draw: lying, hopping, hovering, carried ...);
    //   - a person drawn as a figure: its hands, People.HandY up the figure on its middle line (OnPerson), through the
    //     figure's hand placing (People.Draw: seated, crouched, a race's hand anchors, its size);
    //   - any pawn stood up as a 2D card (no model: other mods' animals and races, models off): the middle of its sprite, the
    //     point the game draws it at, where the card shows it (NoteCard: the card's own transform);
    //   - a pawn no drawer posed this frame or the last (another mod's figure drawer, Api 62; the first-person viewer; a pawn
    //     outside the view; a photo's pass before it drew the pawn): the same points from IsoRim's own placing without the
    //     drawer's step, at its position (Fallback: People.HandHeight, Animals.RopeHeight, the standing card's middle);
    //     anything else (a mech model, a flat or lying sprite) on the ground, where the game puts it;
    //   - the spot end: the game's point (with its packing spot offset) at the height of the hitching spot drawn there
    //     (Forms.HeightOf: 0 for the game's flat caravan packing spot, the top of a model a pack binds to it); any other
    //     target on the ground.
    // Each note is the point's offset from the pawn's DrawPos when drawn, so an end drawn before its pawn this frame (the roper
    // drawn after its animal) still follows where the pawn is now. The layout's offset of a thing (a stair step, a bridge deck:
    // Floors.ExtraMatrix) and its floor (Floors.Drawn) are put on each end when the line is drawn, so a rope between two floors
    // climbs from one to the other. A photo's pass (Api 76, View3D.InPhoto) notes and reads its own notes, as Cards does.
    internal static class Ropes
    {
        // Harness counters (ropecheck, only counted with the probe on): ropes drawn in 3D and handed to the game's line.
        internal static int Drawn3D, DrawnFlat;

        // A raised end's height (true cells) under which the end counts as on the ground.
        private const float GroundEpsilon = 0.01f;
        // How many frames a note stands for its pawn: this frame's, or the last frame's for a pawn drawn after the rope.
        private const int NoteFrames = 2;
        // How often stale notes are dropped (frames).
        private const int PruneFrames = 600;

        internal enum EndKind { Ground, Animal, Person, Card, Spot }

        private struct Note
        {
            public int frame;      // the frame it was noted (or the pawn drawn without one)
            public bool has;       // false: the pawn was last drawn without a pose noted (the rule's fallback)
            public Vector3 offset; // x, z: from the pawn's DrawPos (map rows); y: true height
            public EndKind kind;
        }

        private static readonly Dictionary<Pawn, Note> notes = new Dictionary<Pawn, Note>();
        private static readonly Dictionary<Pawn, Note> photoNotes = new Dictionary<Pawn, Note>();   // (Api 76) a photo's pass
        private static readonly List<Pawn> stale = new List<Pawn>();
        private static int pruned;

        private static Dictionary<Pawn, Note> Now
        {
            get { return View3D.InPhoto ? photoNotes : notes; }
        }

        // A new game (Patches.GameCtor_Postfix): nothing of the last one is kept.
        internal static void Reset()
        {
            notes.Clear();
            photoNotes.Clear();
            last.Clear();
            pruned = 0;
        }

        // A photo's draws start (Photos.Shoot): none of a former photo's notes is kept.
        internal static void BeginPhoto()
        {
            photoNotes.Clear();
        }

        // ---- the rule's points on a figure (figure space: cells at size 1, +z its front, +y up)

        // An animal model: the front of the trunk, at the trunk's middle height. A model whose def gives no body values (a pack's
        // model, bodyCentre 0): half the body model's height, at the front of its bounds as it is turned (ModelDef.rotation).
        internal static Vector3 OnAnimal(ModelDef def, Model body)
        {
            if (def.bodyCentre > 0f || body == null)
            {
                return new Vector3(0f, def.bodyCentre, def.bodyHalfLength);
            }
            return OnAnimalBounds(def, body);
        }

        internal static Vector3 OnAnimalBounds(ModelDef def, Model body)
        {
            Quaternion turn = Quaternion.AngleAxis(def.rotation, Vector3.up);
            float front = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                Vector3 c = turn * new Vector3((k & 1) == 0 ? body.minX : body.maxX, 0f, (k & 2) == 0 ? body.minZ : body.maxZ);
                front = Mathf.Max(front, c.z);
            }
            return new Vector3(0f, body.maxY * 0.5f, front);
        }

        // A person figure: the hands, on the middle line.
        internal static readonly Vector3 OnPerson = new Vector3(0f, People.HandY, 0f);

        // ---- notes from the drawers

        // A pawn on a rope or holding one (the only pawns noted).
        private static bool Wanted(Pawn pawn)
        {
            Pawn_RopeTracker r = pawn != null ? pawn.roping : null;
            return r != null && (r.IsRoped || r.Ropees.Count > 0) && !FigureScope.Active;
        }

        // Patches.RenderPawnAt_Prefix, for every pawn the map camera draws, before it decides how: no note until a drawer notes
        // one this frame (the rule's fallback for it).
        internal static void Drawn(Pawn pawn)
        {
            Prune();
            if (!Wanted(pawn))
            {
                return;
            }
            Now[pawn] = new Note { frame = Time.frameCount, has = false, kind = EndKind.Ground };
        }

        // A drawer's figure as posed: the rule's point (figure space) through local, turned by yaw and moved to at (true cells,
        // map rows).
        internal static void NoteFigure(Pawn pawn, Vector3 at, float yaw, Matrix4x4 local, Vector3 point, EndKind kind)
        {
            if (!Wanted(pawn))
            {
                return;
            }
            Vector3 p = at + Quaternion.AngleAxis(yaw, Vector3.up) * local.MultiplyPoint3x4(point);
            Store(pawn, p, kind);
        }

        // Patches.RenderPawnAt_Prefix, last: a pawn stood up as a 2D card (DrawHook.xform, before the layout's offset), drawn at
        // drawLoc. Never throws (the card stands whatever happens here).
        internal static void NoteCard(Pawn pawn, Vector3 drawLoc, Matrix4x4 xform)
        {
            try
            {
                if (!Wanted(pawn))
                {
                    return;
                }
                Vector3 p = xform.MultiplyPoint3x4(drawLoc);
                Store(pawn, new Vector3(p.x, (p.y - drawLoc.y) * View3D.Squash, p.z), EndKind.Card);   // (the game's altitude left out)
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[IsoRim] Noting a rope on a card failed: " + e, 93621992);
            }
        }

        private static void Store(Pawn pawn, Vector3 p, EndKind kind)
        {
            Vector3 d = pawn.DrawPos;
            Now[pawn] = new Note { frame = Time.frameCount, has = true, offset = new Vector3(p.x - d.x, p.y, p.z - d.z), kind = kind };
        }

        // Every PruneFrames (asked for each pawn drawn): notes of pawns gone (destroyed, despawned) or not drawn for that long are
        // dropped. A new game clears them all (Reset).
        private static void Prune()
        {
            int now = Time.frameCount;
            if (now - pruned < PruneFrames)
            {
                return;
            }
            pruned = now;
            foreach (Dictionary<Pawn, Note> set in new[] { notes, photoNotes })
            {
                foreach (KeyValuePair<Pawn, Note> kv in set)
                {
                    if (now - kv.Value.frame > PruneFrames || kv.Key.Destroyed || !kv.Key.Spawned)
                    {
                        stale.Add(kv.Key);
                    }
                }
                for (int i = 0; i < stale.Count; i++)
                {
                    set.Remove(stale[i]);
                    last.Remove(stale[i]);
                }
                stale.Clear();
            }
        }

        // ---- the ends

        // A pawn's end: flat is the game's point for it (its DrawPos on the ground). True cells (y the height), map rows.
        private static Vector3 PawnEnd(Pawn pawn, Vector3 flat, out EndKind kind)
        {
            Note n;
            if (Now.TryGetValue(pawn, out n) && n.has && Time.frameCount - n.frame < NoteFrames)
            {
                kind = n.kind;
                return new Vector3(flat.x + n.offset.x, n.offset.y, flat.z + n.offset.z);
            }
            return Fallback(pawn, flat, out kind);
        }

        // The rule for a pawn no drawer posed this frame or the last, from IsoRim's own placing without the drawer's step, at its
        // position: a person figure's hands (People.HandHeight: seated, crouched, on a host; not lying), an animal model's trunk
        // point (Animals.RopeHeight: standing on its own feet), a standing pawn's card middle (the card placing of
        // RenderPawnAt_Prefix); else on the ground.
        private static Vector3 Fallback(Pawn pawn, Vector3 flat, out EndKind kind)
        {
            float h;
            if (Patches.DrawnAsModel(pawn))
            {
                if (pawn.RaceProps.Humanlike ? People.HandHeight(pawn, out h) : Animals.RopeHeight(pawn, out h))
                {
                    kind = pawn.RaceProps.Humanlike ? EndKind.Person : EndKind.Animal;
                    return new Vector3(flat.x, h, flat.z);
                }
            }
            else if (IsoRimMod.Settings.uprightPawns && pawn.Spawned && !pawn.Dead && pawn.GetPosture() == PawnPosture.Standing)
            {
                float sprite = Patches.CardHeight(pawn);
                Vector3 at = new Vector3(flat.x, pawn.DrawPos.y, flat.z);
                Vector3 p = Patches.CardPlacing(Patches.CardPivot(at, sprite), Patches.CardFeet(pawn, at, sprite)).MultiplyPoint3x4(at);
                kind = EndKind.Card;
                return new Vector3(p.x, (p.y - at.y) * View3D.Squash, p.z);
            }
            kind = EndKind.Ground;
            return new Vector3(flat.x, 0f, flat.z);
        }

        // The hitching spot a rope to a cell is tied at, as the game knows it: its own (RopedToHitchingSpot), or the caravan packing
        // spot on the cell (the one RopingDraw shifts the end for). Null: any other target, on the ground.
        private static Thing HitchingSpot(Pawn pawn, LocalTargetInfo to)
        {
            Pawn_RopeTracker rope = pawn.roping;
            if (rope.RopedToHitchingSpot != null)
            {
                return rope.RopedToHitchingSpot;
            }
            return !to.HasThing && pawn.Map != null && to.Cell.InBounds(pawn.Map) ? to.Cell.GetFirstThing(pawn.Map, ThingDefOf.CaravanPackingSpot) : null;
        }

        // ---- drawing

        // Replaces GenDraw.DrawLineBetween(A, B, layer, mat, lineWidth) in Pawn_RopeTracker.RopingDraw (pawn: the ropee).
        public static void DrawLine(Vector3 A, Vector3 B, float layer, Material mat, float lineWidth, Pawn pawn)
        {
            if (View3D.Ready && pawn != null && pawn.roping != null)
            {
                try
                {
                    if (Draw3D(A, B, mat, lineWidth, pawn))
                    {
                        return;
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[IsoRim] Drawing a rope in 3D failed: " + e, 93621991);
                }
            }
            if (Probe.On)
            {
                DrawnFlat++;
            }
            GenDraw.DrawLineBetween(A, B, layer, mat, lineWidth);
        }

        private static bool Draw3D(Vector3 A, Vector3 B, Material mat, float lineWidth, Pawn pawn)
        {
            LocalTargetInfo to = pawn.roping.RopedTo;
            EndKind ka, kb;
            Vector3 a = PawnEnd(pawn, A, out ka);
            Vector3 b;
            Thing other;
            if (to.Thing is Pawn roper)
            {
                other = roper;
                b = PawnEnd(roper, B, out kb);
            }
            else
            {
                Thing spot = HitchingSpot(pawn, to);
                other = spot ?? (to.HasThing ? to.Thing : null);
                b = new Vector3(B.x, spot != null ? Mathf.Max(0f, Forms.HeightOf(spot)) : 0f, B.z);
                kb = spot != null ? EndKind.Spot : EndKind.Ground;
            }
            if (a.y < GroundEpsilon && b.y < GroundEpsilon)
            {
                return false;   // neither end raised: the game's line
            }
            float s = View3D.Squash;
            Vector3 da = Placed(pawn, a, s);
            Vector3 db = Placed(other, b, s);
            if (Probe.On && !View3D.InPhoto)
            {
                Last(pawn, a, b, ka, kb);
            }
            if (!Floors.Drawn(ref da) || !Floors.Drawn(ref db))
            {
                return true;   // an end on a hidden floor: no rope, as the game's lines there
            }
            // The game's plane (lineWidth across, the length along, A at its +z end as GenDraw.DrawLineBetween lays it), from b
            // to a through the air, both ends on their floors already.
            Vector3 ta = new Vector3(da.x, da.y * s, da.z);
            Vector3 tb = new Vector3(db.x, db.y * s, db.z);
            Matrix4x4 m;
            if (View3D.FacingStrip((ta + tb) * 0.5f, ta - tb, lineWidth, out m))
            {
                bool was = Floors.InDrawnSpace;
                Floors.InDrawnSpace = true;
                try
                {
                    Graphics.DrawMesh(MeshPool.plane10, m, mat, 0);
                }
                finally
                {
                    Floors.InDrawnSpace = was;
                }
            }
            if (Probe.On)
            {
                Drawn3D++;
            }
            return true;
        }

        // A true-space end of a thing, in drawn space (height squashed) with the layout's offset of the thing (Floors.ExtraMatrix).
        private static Vector3 Placed(Thing t, Vector3 p, float s)
        {
            Vector3 d = new Vector3(p.x, p.y / s, p.z);
            return t != null ? Floors.ExtraMatrix(t).MultiplyPoint3x4(d) : d;
        }

        // ---- the hook

        // Pawn_RopeTracker.RopingDraw: its call of GenDraw.DrawLineBetween(Vector3, Vector3, float, Material, float) goes to
        // DrawLine with the ropee (the tracker's pawn) added. Not found: the game's line stays (a warning).
        internal static void Patch(Harmony h)
        {
            MethodInfo target = AccessTools.Method(typeof(Pawn_RopeTracker), nameof(Pawn_RopeTracker.RopingDraw));
            if (target == null || LineCall == null || PawnField == null)
            {
                Log.Warning("[IsoRim] Ropes in 3D: the game's rope drawing was not found; ropes stay flat on the ground.");
                return;
            }
            h.Patch(target, transpiler: new HarmonyMethod(typeof(Ropes), nameof(RopingDraw_Transpiler)));
            if (!Hooked)
            {
                Log.Warning("[IsoRim] Ropes in 3D: the rope's line was not found in Pawn_RopeTracker.RopingDraw; ropes stay flat on the ground.");
            }
        }

        // The transpiler replaced the line (Patches lists the hook; harness: ropecheck).
        internal static bool Hooked;

        private static readonly MethodInfo LineCall = AccessTools.Method(typeof(GenDraw), nameof(GenDraw.DrawLineBetween),
            new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(Material), typeof(float) });
        private static readonly FieldInfo PawnField = AccessTools.Field(typeof(Pawn_RopeTracker), "pawn");

        public static IEnumerable<CodeInstruction> RopingDraw_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            MethodInfo ours = AccessTools.Method(typeof(Ropes), nameof(DrawLine));
            int n = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].Calls(LineCall))
                {
                    // ... A, B, layer, mat, lineWidth on the stack; then this.pawn; then DrawLine (the call's labels on the first one)
                    CodeInstruction self = new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
                    self.labels.AddRange(code[i].labels);
                    self.blocks.AddRange(code[i].blocks);
                    code[i] = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, ours);
                    code.Insert(i, new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld, PawnField));
                    code.Insert(i, self);
                    i += 2;
                    n++;
                }
            }
            Hooked = n > 0;
            return code;
        }

        // ---- harness (ropecheck)

        internal struct Ends
        {
            public int frame;
            public Vector3 a, b;     // true cells, map rows: the ropee's end and the other
            public EndKind ka, kb;
        }

        private static readonly Dictionary<Pawn, Ends> last = new Dictionary<Pawn, Ends>();

        private static void Last(Pawn pawn, Vector3 a, Vector3 b, EndKind ka, EndKind kb)
        {
            last[pawn] = new Ends { frame = Time.frameCount, a = a, b = b, ka = ka, kb = kb };
        }

        internal static bool LastEnds(Pawn pawn, out Ends e)
        {
            return last.TryGetValue(pawn, out e);
        }

        // The frame the map camera last drew a pawn on a rope or holding one (-1: not in the notes).
        internal static int DrawnFrame(Pawn pawn)
        {
            Note n;
            return pawn != null && notes.TryGetValue(pawn, out n) ? n.frame : -1;
        }
    }
}
