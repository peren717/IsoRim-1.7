using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace IsoRim
{
    // Harness-only keys for ropes in 3D (Ropes.cs). Every pawn and building is the player's, made with a fixed seed per cell;
    // the rope jobs are the game's own (its rope work giver, its caravan forming), run by ticking the game.
    //   ropepawn=x,z,kind[,floor]      a pawn: kind "colonist" (adult, drafted: stands still) or an animal's PawnKindDef (adult);
    //                                  floor k: the cell k floors up (Floors.Stacked, ProjectZ)
    //   ropething=x,z,def[,floor[,rot]] a building (CaravanPackingSpot, PenMarker ...), wood if made from stuff
    //   ropefence=x0,z0,x1,z1,gx,gz    a wooden fence round the rect, a fence gate at (gx,gz)
    //   ropejob=cx,cz,ax,az[,floor]    the colonist takes the animal as the game's rope work giver says (TakeToPen: to a pen,
    //                                  else a caravan packing spot), forced as a player's order
    //   ropecaravan=cx,cz,mx,mz,ax,az[,ax,az ...]   the colonist and the animals form a caravan (the game's
    //                                  CaravanFormingUtility.StartFormingCaravan) meeting at (mx,mz)
    //   ropequiet=1                    every colonist not holding a rope and not forming a caravan drafted (stands still: no
    //                                  rope work of its own on the next fixture's animals)
    //   ropeuntil=roping|tied,max[,extra[,count]]  ticks until a colonist holds count ropes (default 1) / an animal is tied to
    //                                  a spot (at most max), then extra ticks
    //   ropecheck=label[,3d|flat]      every roped pawn's rope as last drawn: each end's kind and height against the rule
    //                                  recomputed here; 3d: every rope drawn in 3D, raised ends above the ground and as the
    //                                  rule says; flat (3D view off): nothing drawn in 3D since the last check, the game's line
    //   ropephoto=x,z,yaw,label        one photo (Api 76) of the cell from camera turn yaw, saved as renders/<tag>/<label>.png
    //   ropebounds=1                   every animal model: the rule point from its body values and from its bounds alone
    //   ropestub=1|0                   a stub figure drawer (Api 62, Api.AddFigureDrawer) takes over every person and animal
    //                                  on a rope and draws nothing (as another mod's drawer would draw them): their rope ends
    //                                  come from the rule's fallback (Ropes.Fallback); 0 removes it
    public static partial class Probe
    {
        private static int ropeChecked3D, ropeCheckedFlat;
        private static FigureDrawer ropeStub;

        private static IntVec3 RopeCell(Map map, string[] a, int x, int z, int floorAt)
        {
            IntVec3 c = new IntVec3(I(a[x]), 0, I(a[z]));
            int k = a.Length > floorAt && a[floorAt] != "-" ? I(a[floorAt]) : 0;
            return k > 0 ? Floors.Stacked(map, c, k) : c;
        }

        private static bool RopeKey(string key, string[] a, Map map)
        {
            switch (key)
            {
                case "ropepawn":
                {
                    IntVec3 c = RopeCell(map, a, 0, 1, 3);
                    bool colonist = a[2] == "colonist";
                    PawnKindDef kind = colonist ? PawnKindDefOf.Colonist : DefDatabase<PawnKindDef>.GetNamed(a[2]);
                    Rand.PushState(Gen.HashCombineInt(I(a[0]), I(a[1]) * 7919 + 59));   // fixed seed per cell: the same pawn every run
                    Pawn p;
                    try
                    {
                        PawnGenerationRequest req = colonist
                            ? new PawnGenerationRequest(kind, Faction.OfPlayer, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                                canGeneratePawnRelations: false, fixedBiologicalAge: 30f, fixedChronologicalAge: 30f, developmentalStages: DevelopmentalStage.Adult)
                            : new PawnGenerationRequest(kind, Faction.OfPlayer, fixedBiologicalAge: 5f, fixedChronologicalAge: 5f);
                        p = PawnGenerator.GeneratePawn(req);
                    }
                    finally
                    {
                        Rand.PopState();
                    }
                    GenSpawn.Spawn(p, c, map, Rot4.South);
                    if (colonist && p.drafter != null)
                    {
                        p.drafter.Drafted = true;
                    }
                    ModelEntry e;
                    Log.Message("[IsoRim probe] ropepawn " + p.kindDef.defName + " " + p.LabelShort + " at " + p.Position + " model "
                        + (ModelLibrary.TryGet(p.def, out e) && e.HasModel) + " bound " + (ModelLibrary.HowBound(p.def) ?? "none") + " 3D " + Patches.DrawnAsModel(p));
                    return true;
                }
                case "ropething":
                {
                    IntVec3 c = RopeCell(map, a, 0, 1, 3);
                    ThingDef def = DefDatabase<ThingDef>.GetNamed(a[2]);
                    Thing t = ThingMaker.MakeThing(def, def.MadeFromStuff ? ThingDefOf.WoodLog : null);
                    t.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(t, c, map, a.Length > 4 ? new Rot4(I(a[4])) : Rot4.North);
                    Log.Message("[IsoRim probe] ropething " + def.defName + " at " + c + " drawn height " + Forms.HeightOf(t).ToString("0.000"));
                    return true;
                }
                case "ropefence":
                {
                    CellRect r = CellRect.FromLimits(I(a[0]), I(a[1]), I(a[2]), I(a[3]));
                    IntVec3 gate = new IntVec3(I(a[4]), 0, I(a[5]));
                    foreach (IntVec3 c in r.EdgeCells)
                    {
                        ThingDef def = DefDatabase<ThingDef>.GetNamed(c == gate ? "FenceGate" : "Fence");
                        Thing t = ThingMaker.MakeThing(def, ThingDefOf.WoodLog);
                        t.SetFaction(Faction.OfPlayer);
                        GenSpawn.Spawn(t, c, map, Rot4.North);
                    }
                    return true;
                }
                case "ropejob":
                {
                    int k = a.Length > 4 ? I(a[4]) : 0;
                    Pawn roper = RopePawnAt(map, I(a[0]), I(a[1]), k);
                    Pawn animal = RopePawnAt(map, I(a[2]), I(a[3]), k);
                    WorkGiverDef wg = DefDatabase<WorkGiverDef>.GetNamed("TakeToPen");
                    Job job = roper != null && animal != null ? ((WorkGiver_Scanner)wg.Worker).JobOnThing(roper, animal, true) : null;
                    if (job == null)
                    {
                        Log.Warning("[IsoRim probe] ropejob: no rope job for " + (roper?.LabelShort ?? "nobody") + " and " + (animal?.LabelShort ?? "nothing"));
                        return true;
                    }
                    roper.drafter.Drafted = false;
                    job.playerForced = true;
                    roper.jobs.StartJob(job, JobCondition.InterruptForced);
                    Log.Message("[IsoRim probe] ropejob " + roper.LabelShort + " -> " + animal.LabelShort + ": " + job.def.defName + " " + (roper.CurJob == job));
                    return true;
                }
                case "ropecaravan":
                {
                    Pawn roper = RopePawnAt(map, I(a[0]), I(a[1]), 0);
                    List<Pawn> pawns = new List<Pawn> { roper };
                    for (int i = 4; i + 1 < a.Length; i += 2)
                    {
                        Pawn an = RopePawnAt(map, I(a[i]), I(a[i + 1]), 0);
                        if (an != null)
                        {
                            pawns.Add(an);
                        }
                    }
                    if (roper == null || pawns.Count < 2)
                    {
                        Log.Warning("[IsoRim probe] ropecaravan: no colonist or no animals");
                        return true;
                    }
                    roper.drafter.Drafted = false;
                    IntVec3 meet = new IntVec3(I(a[2]), 0, I(a[3]));
                    IntVec3 exit;
                    Rand.PushState(4711);
                    try
                    {
                        if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map), map, 0f, out exit))
                        {
                            exit = meet;
                        }
                    }
                    finally
                    {
                        Rand.PopState();
                    }
                    CaravanFormingUtility.StartFormingCaravan(pawns, new List<Pawn>(), Faction.OfPlayer, new List<TransferableOneWay>(), meet, exit, map.Tile, PlanetTile.Invalid);
                    Log.Message("[IsoRim probe] ropecaravan " + string.Join(", ", pawns.Select(x => x.LabelShort)) + " meeting at " + meet + ", exit " + exit
                        + ", lord " + (roper.GetLord()?.LordJob?.GetType().Name ?? "none"));
                    return true;
                }
                case "ropeuntil":
                {
                    int limit = Mathf.Clamp(I(a[1]), 1, 900), extra = a.Length > 2 ? Mathf.Clamp(I(a[2]), 0, 900) : 0, done = 0;
                    int count = a.Length > 3 ? Mathf.Max(1, I(a[3])) : 1;
                    // (this fixture's pawns only: not the ones roping or tied already when it starts)
                    HashSet<Pawn> before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned.Where(p => p.roping != null && (p.roping.Ropees.Count > 0 || p.roping.IsRopedToSpot)));
                    Func<bool> reached = a[0] == "tied"
                        ? (Func<bool>)(() => map.mapPawns.AllPawnsSpawned.Any(p => !before.Contains(p) && p.roping != null && p.roping.IsRopedToSpot))
                        : () => map.mapPawns.AllPawnsSpawned.Any(p => !before.Contains(p) && p.roping != null && p.roping.Ropees.Count >= count);
                    while (done < limit && !reached())
                    {
                        Find.TickManager.DoSingleTick();
                        done++;
                    }
                    bool hit = reached();
                    for (int i = 0; i < extra; i++)
                    {
                        Find.TickManager.DoSingleTick();
                    }
                    foreach (Pawn tp in map.mapPawns.AllPawnsSpawned)
                    {
                        tp.Drawer.tweener.ResetTweenedPosToRoot();   // paused game: the drawn position follows the ticks
                    }
                    lastTicks = Find.TickManager.TicksGame;
                    Log.Message("[IsoRim probe] ropeuntil " + a[0] + ": " + (hit ? "reached after " + done : "NOT reached in " + done) + " ticks, then " + extra);
                    return true;
                }
                case "ropecheck":
                    RopeCheck(map, a[0], a.Length > 1 ? a[1] : "3d");
                    return true;
                case "ropebounds":
                {
                    // Every animal model on the map: the rule's point from its def's body values and from its model's bounds alone
                    // (Ropes.OnAnimalBounds: what a pack model without body values gets), figure space at size 1.
                    foreach (Pawn p in map.mapPawns.AllPawnsSpawned.OrderBy(x => x.thingIDNumber))
                    {
                        ModelEntry me;
                        if (p.RaceProps.Humanlike || !ModelLibrary.TryGet(p.def, out me) || !me.def.animal || !me.HasModel)
                        {
                            continue;
                        }
                        Model body = Corpses.Body(p, me.Pick(p));
                        Log.Message("[IsoRim probe] ropebounds " + p.def.defName + ": values " + Ropes.OnAnimal(me.def, body).ToString("F3")
                            + ", bounds only " + (body != null ? Ropes.OnAnimalBounds(me.def, body).ToString("F3") : "no model"));
                    }
                    return true;
                }
                case "ropephoto":
                {
                    // ropephoto=x,z,yaw,label: one photo (Api 76) of the cell from another camera turn, saved as renders/<tag>/<label>.png;
                    // the shown view's rope ends must stay as the rule says (the next ropecheck), the photo shows its own.
                    string name = a[3];
                    bool asked = Api.CaptureView(map, ViewPose.Orbit(new Vector3(F(a[0]) + 0.5f, 0f, F(a[1]) + 0.5f), F(a[2]), View3D.Pitch, false, 5f),
                        new CaptureViewOptions { Width = 1280, Height = 720 }, tex =>
                        {
                            if (tex == null)
                            {
                                Log.Warning("[IsoRim probe] ropephoto " + name + ": no photo");
                                return;
                            }
                            string dir = System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "renders", HarnessTag());
                            System.IO.Directory.CreateDirectory(dir);
                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                            UnityEngine.Object.Destroy(tex);
                            Log.Message("[IsoRim probe] ropephoto " + name + " saved");
                        });
                    Log.Message("[IsoRim probe] ropephoto " + name + " asked " + asked);
                    return true;
                }
                case "ropestub":
                    if (ropeStub != null)
                    {
                        Api.RemoveFigureDrawer(ropeStub);
                        ropeStub = null;
                    }
                    if (a[0] == "1")
                    {
                        ropeStub = ctx => ctx.Pawn != null && ctx.Pawn.roping != null && (ctx.Pawn.roping.IsRoped || ctx.Pawn.roping.Ropees.Count > 0);
                        Api.AddFigureDrawer(ropeStub, FigureKinds.People | FigureKinds.Animals);
                    }
                    Log.Message("[IsoRim probe] ropestub " + a[0]);
                    return true;
                case "ropequiet":
                {
                    int n = 0;
                    foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                    {
                        if (p.drafter != null && !p.Drafted && p.roping.Ropees.Count == 0 && p.GetLord() == null)
                        {
                            p.drafter.Drafted = true;
                            n++;
                        }
                    }
                    Log.Message("[IsoRim probe] ropequiet: " + n + " colonists drafted");
                    return true;
                }
            }
            return false;
        }

        private static Pawn RopePawnAt(Map map, int x, int z, int floor)
        {
            IntVec3 c = new IntVec3(x, 0, z);
            if (floor > 0)
            {
                c = Floors.Stacked(map, c, floor);
            }
            return c.IsValid && c.InBounds(map) ? c.GetFirstPawn(map) : null;
        }

        private static void RopeCheck(Map map, string label, string mode)
        {
            int drawn3D = Ropes.Drawn3D - ropeChecked3D, drawnFlat = Ropes.DrawnFlat - ropeCheckedFlat;
            ropeChecked3D = Ropes.Drawn3D;
            ropeCheckedFlat = Ropes.DrawnFlat;
            List<Pawn> roped = map.mapPawns.AllPawnsSpawned.Where(p => p.roping != null && p.roping.IsRoped).OrderBy(p => p.thingIDNumber).ToList();
            bool pass = Ropes.Hooked && roped.Count > 0;
            Log.Message("[IsoRim probe] ropecheck " + label + " (" + mode + "): hooked " + Ropes.Hooked + ", ropes " + roped.Count + ", drawn in 3D " + drawn3D
                + ", game's line " + drawnFlat + " since the last check");
            if (mode == "flat")
            {
                pass &= drawn3D == 0 && drawnFlat > 0;
            }
            else
            {
                int seen = 0;
                foreach (Pawn p in roped)
                {
                    Ropes.Ends e;
                    bool fresh = Ropes.LastEnds(p, out e) && Time.frameCount - e.frame <= 3;
                    if (!fresh && Time.frameCount - Ropes.DrawnFrame(p) > 3)
                    {
                        Log.Message("[IsoRim probe] ropecheck " + label + " " + p.def.defName + " at " + p.Position + ": not drawn (out of the view), skipped");
                        continue;
                    }
                    seen++;
                    Thing other = p.roping.RopedTo.Thing ?? (Thing)p.roping.RopedToHitchingSpot;
                    string line = "[IsoRim probe] ropecheck " + label + " " + p.def.defName + " -> " + (other != null ? other.def.defName : p.roping.RopedTo.Cell.ToString())
                        + (fresh ? "" : " NOT DRAWN IN 3D (last " + (Ropes.LastEnds(p, out e) ? (Time.frameCount - e.frame) + " frames ago)" : "never)"));
                    bool ok = fresh;
                    if (fresh)
                    {
                        ok &= RopeEndOk(p, e.a, e.ka, ref line, "animal end");
                        ok &= RopeEndOk(p.roping.RopedTo.Thing ?? (Thing)p.roping.RopedToHitchingSpot, e.b, e.kb, ref line, "other end");
                    }
                    Log.Message(line + (ok ? " ok" : " BAD"));
                    pass &= ok;
                }
                pass &= seen > 0;
            }
            Log.Message("[IsoRim probe] CHECK " + (pass ? "PASS" : "FAIL") + " ropes " + label + " (" + mode + ")");
        }

        // One end: raised as the rule says for its kind (the expectation recomputed from the drawers' values), the spot at
        // its drawn height, the ground at 0.
        private static bool RopeEndOk(Thing t, Vector3 end, Ropes.EndKind kind, ref string line, string which)
        {
            Pawn p = t as Pawn;
            float expect = 0f, tol = 0.02f;
            switch (kind)
            {
                case Ropes.EndKind.Animal:
                {
                    ModelEntry me;
                    if (p != null && ModelLibrary.TryGet(p.def, out me))
                    {
                        float size = me.def.scale * Animals.SizeOf(p);
                        expect = Ropes.OnAnimal(me.def, Corpses.Body(p, me.Pick(p))).y * size + Hover.Current(p);
                        tol = Mathf.Max(0.05f, 0.1f * me.def.legLength * size);   // its step's bob
                    }
                    break;
                }
                case Ropes.EndKind.Person:
                {
                    People.Look look = People.LastLook(p);
                    expect = People.HandY * (look != null ? look.size : 1f);
                    tol = 0.06f;   // its step's bob and sway
                    break;
                }
                case Ropes.EndKind.Card:
                {
                    float sprite = Patches.CardHeight(p);   // the card's sprite height (Patches.RenderPawnAt_Prefix)
                    expect = sprite * IsoRimMod.Settings.feetOffset * Mathf.Cos(View3D.Pitch * Mathf.Deg2Rad);   // up the tilted card
                    tol = 0.03f;
                    break;
                }
                case Ropes.EndKind.Spot:
                    expect = t != null ? Mathf.Max(0f, Forms.HeightOf(t)) : 0f;
                    break;
            }
            bool raised = kind == Ropes.EndKind.Animal || kind == Ropes.EndKind.Person || kind == Ropes.EndKind.Card;
            bool ok = Mathf.Abs(end.y - expect) <= tol && (!raised || end.y > 0.05f);
            line += "; " + which + " " + kind + " at (" + end.x.ToString("0.00") + ", " + end.z.ToString("0.00") + ") height " + end.y.ToString("0.000")
                + " rule " + expect.ToString("0.000") + " +-" + tol.ToString("0.00") + (ok ? "" : " (off)");
            return ok;
        }
    }
}
