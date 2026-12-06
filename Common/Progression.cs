using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace TBARX.Common;

public sealed class CheckDef
{
	public string Tag;
	public int Tier;
	public Func<StandPlayer, bool> Done;
	public Func<string> Name;
	public int[] Heads = Array.Empty<int>();
	public bool AllHeads;
	public int Item;
	public List<int[]> KillGroups = new();
}

public class Progression : ModSystem
{
	public static List<CheckDef> List { get; private set; } = new();
	public static int VanillaCount { get; private set; } = 17;

	public override void PostSetupContent() => Build();
	public override void Unload() { List = new(); flags.Clear(); }

	static int Cal(string name) => ModContent.TryFind<ModNPC>("CalamityMod", name, out var m) ? m.Type : 0;
	static int CalItem(string name) => ModContent.TryFind<ModItem>("CalamityMod", name, out var m) ? m.Type : 0;
	static string N(int type) => type > 0 ? Lang.GetNPCNameValue(type) : "?";
	static string I(int type) => type > 0 ? Lang.GetItemNameValue(type) : "?";

	static CheckDef Boss(string tag, int tier, params int[] types)
	{
		int t0 = types.Length > 0 ? types[0] : 0;
		var d = new CheckDef { Tag = tag, Tier = tier, Heads = new[] { t0 }, Name = () => N(t0) };
		d.Done = sp => sp.Kills.Contains(tag);
		d.KillGroups.Add(types);
		return d;
	}

	static void Build()
	{
		bool cal = StandLevels.Calamity;
		var L = new List<CheckDef>();
		int Pre = 0, Hm = 1, Post = 2;

		CheckDef mana200 = new() { Tag = "mana200", Tier = Pre, Item = ItemID.ManaCrystal, Name = () => Loc.T("Checks.Mana200"), Done = sp => sp.Player.statManaMax >= 200 };
		CheckDef life400 = new() { Tag = "life400", Tier = Pre, Item = ItemID.LifeCrystal, Name = () => Loc.T("Checks.Life400"), Done = sp => sp.Player.statLifeMax >= 400 };
		CheckDef life500 = new() { Tag = "life500", Tier = Hm, Item = ItemID.LifeFruit, Name = () => Loc.T("Checks.Life500"), Done = sp => sp.Player.statLifeMax >= 500 };

		var kingSlime = Boss("kingslime", Pre, NPCID.KingSlime);
		var eoc = Boss("eoc", Pre, NPCID.EyeofCthulhu);
		var evil = new CheckDef { Tag = "evil", AllHeads = true, Tier = Pre, Heads = new int[] { NPCID.EaterofWorldsHead, NPCID.BrainofCthulhu }, Name = () => Loc.T("Checks.Or", N(NPCID.EaterofWorldsHead), N(NPCID.BrainofCthulhu)), Done = sp => sp.Kills.Contains("evil") };
		evil.KillGroups.Add(new int[] { NPCID.EaterofWorldsHead, NPCID.EaterofWorldsBody, NPCID.EaterofWorldsTail });
		evil.KillGroups.Add(new int[] { NPCID.BrainofCthulhu });
		var queenBee = Boss("queenbee", Pre, NPCID.QueenBee);
		var skeletron = Boss("skeletron", Pre, NPCID.SkeletronHead);
		var wof = Boss("wof", Pre, NPCID.WallofFlesh);
		var queenSlime = Boss("queenslime", Hm, NPCID.QueenSlimeBoss);
		var mechs = new CheckDef { Tag = "mechs", AllHeads = true, Tier = Hm, Heads = new int[] { NPCID.TheDestroyer, NPCID.Retinazer, NPCID.SkeletronPrime }, Name = () => Loc.T("Checks.Mechs"),
			Done = sp => sp.Kills.Contains("mech1") && sp.Kills.Contains("mech2") && sp.Kills.Contains("mech3") };
		var plantera = Boss("plantera", Hm, NPCID.Plantera);
		var golem = Boss("golem", Hm, NPCID.Golem);
		golem.Heads = new int[] { NPCID.Golem, NPCID.GolemHead, NPCID.GolemHeadFree };
		var fishron = Boss("fishron", Hm, NPCID.DukeFishron);
		var eol = Boss("eol", Hm, NPCID.HallowBoss);
		var cultist = Boss("cultist", Hm, NPCID.CultistBoss);
		var moonLord = Boss("moonlord", Hm, NPCID.MoonLordCore);
		moonLord.Heads = new int[] { NPCID.MoonLordHead };

		if (!cal)
		{
			L.AddRange(new[] { life400, mana200, kingSlime, eoc, evil, queenBee, skeletron, wof,
				queenSlime, mechs, life500, plantera, golem, fishron, eol, cultist, moonLord });
			VanillaCount = L.Count;
		}
		else
		{
			VanillaCount = 17;
			var desertScourge = Boss("desertscourge", Pre, Cal("DesertScourgeHead"));
			var crabulon = Boss("crabulon", Pre, Cal("Crabulon"));
			int hive = Cal("HiveMind"), perf = Cal("PerforatorHive");
			var calEvil = new CheckDef { Tag = "calevil", AllHeads = true, Tier = Pre, Heads = new[] { hive, perf }, Name = () => Loc.T("Checks.Or", N(hive), N(perf)), Done = sp => sp.Kills.Contains("calevil") };
			calEvil.KillGroups.Add(new[] { hive }); calEvil.KillGroups.Add(new[] { perf });
			var slimeGod = Boss("slimegod", Pre, Cal("SlimeGodCore"));
			var cryogen = Boss("cryogen", Hm, Cal("Cryogen"));
			var aquatic = Boss("aquaticscourge", Hm, Cal("AquaticScourgeHead"));
			var brimstone = Boss("brimstone", Hm, Cal("BrimstoneElemental"));
			var calClone = Boss("calclone", Hm, Cal("CalamitasClone"));
			int levi = Cal("Leviathan"), ana = Cal("Anahita");
			var leviathan = new CheckDef { Tag = "leviathan", AllHeads = true, Tier = Hm, Heads = new[] { levi, ana }, Name = () => Loc.T("Checks.And", N(levi), N(ana)), Done = sp => sp.Kills.Contains("leviathan") };
			leviathan.KillGroups.Add(new[] { levi, ana });
			var aureus = Boss("aureus", Hm, Cal("AstrumAureus"));
			var plague = Boss("plaguebringer", Hm, Cal("PlaguebringerGoliath"));
			var ravager = Boss("ravager", Hm, Cal("RavagerBody"));
			var deus = Boss("deus", Hm, Cal("AstrumDeusHead"));
			int gC = Cal("ProfanedGuardianCommander"), gD = Cal("ProfanedGuardianDefender"), gH = Cal("ProfanedGuardianHealer");
			var guardians = new CheckDef { Tag = "guardians", Tier = Post, Heads = new[] { gC }, Name = () => Loc.T("Checks.ProfanedGuardians"), Done = sp => sp.Kills.Contains("guardians") };
			guardians.KillGroups.Add(new[] { gC, gD, gH });
			var folly = Boss("dragonfolly", Post, Cal("Dragonfolly"));
			var prov = Boss("providence", Post, Cal("Providence"));
			var weaver = Boss("stormweaver", Post, Cal("StormWeaverHead"));
			var cvoid = Boss("ceaselessvoid", Post, Cal("CeaselessVoid"));
			var signus = Boss("signus", Post, Cal("Signus"));
			var polter = Boss("polterghast", Post, Cal("Polterghast"));
			var oldDuke = Boss("oldduke", Post, Cal("OldDuke"));
			var dog = Boss("dog", Post, Cal("DevourerofGodsHead"));
			var yharon = Boss("yharon", Post, Cal("Yharon"));
			int ares = Cal("AresBody"), than = Cal("ThanatosHead"), apo = Cal("Apollo"), art = Cal("Artemis");
			var exo = new CheckDef { Tag = "exo", AllHeads = true, Tier = Post, Heads = new[] { ares, than, art }, Name = () => Loc.T("Checks.ExoMechs"), Done = sp => sp.Kills.Contains("exo") };
			exo.KillGroups.Add(new[] { ares, than, apo, art });
			var scal = Boss("scal", Post, Cal("SupremeCalamitas"));

			CheckDef Booster(string tag, int tier, string cls)
			{
				int it = CalItem(cls);
				var f = ConsumedCheck(cls);
				return new CheckDef { Tag = tag, Tier = tier, Item = it, Name = () => Loc.T("Checks.Consume", I(it)), Done = sp => f != null && f(sp.Player) };
			}
			var tangerine = Booster("tangerine", Hm, "SanguineTangerine");
			var miracle = Booster("miraclefruit", Hm, "MiracleFruit");
			var cloudberry = Booster("cloudberry", Post, "TaintedCloudberry");
			var strawberry = Booster("strawberry", Post, "SacredStrawberry");
			var comet = Booster("cometshard", Hm, "CometShard");
			var ethereal = Booster("etherealcore", Hm, "EtherealCore");
			var phantom = Booster("phantomheart", Post, "PhantomHeart");

			L.AddRange(new[] {
				life400, mana200, kingSlime, desertScourge, eoc, crabulon, evil, calEvil, queenBee, skeletron, slimeGod, wof,
				queenSlime, cryogen, comet, aquatic, brimstone, mechs, life500, tangerine, calClone, plantera, leviathan, aureus,
				golem, miracle, plague, fishron, ravager, eol, cultist, deus, ethereal, moonLord,
				guardians, folly, prov, cloudberry, weaver, cvoid, signus, polter, phantom, oldDuke, dog, yharon, strawberry, exo, scal });
		}
		List = L;
		StandLevels.MaxLevelValue = L.Count;
		BuildFlags();
	}

	static Func<Player, bool> ConsumedCheck(string cls)
	{
		try
		{
			if (!ModContent.TryFind<ModItem>("CalamityMod", cls, out var item)) return null;
			MethodInfo m = item.GetType().GetMethod("HasConsumedBefore", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance, null, new[] { typeof(Player) }, null);
			if (m == null) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: HasConsumedBefore not found in " + cls); return null; }
			if (m.IsStatic) return (Func<Player, bool>)Delegate.CreateDelegate(typeof(Func<Player, bool>), m);
			return p => (bool)m.Invoke(item, new object[] { p });
		}
		catch (Exception e) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: " + cls + " (" + e.Message + ")"); return null; }
	}

	static readonly List<(string tag, Func<bool> get)> flags = new();
	static bool[] prev;

	static void BuildFlags()
	{
		flags.Clear();
		void V(string tag, Func<bool> g) => flags.Add((tag, g));
		V("kingslime", () => NPC.downedSlimeKing);
		V("eoc", () => NPC.downedBoss1);
		V("evil", () => NPC.downedBoss2);
		V("queenbee", () => NPC.downedQueenBee);
		V("skeletron", () => NPC.downedBoss3);
		V("wof", () => Main.hardMode);
		V("queenslime", () => NPC.downedQueenSlime);
		V("mech1", () => NPC.downedMechBoss1);
		V("mech2", () => NPC.downedMechBoss2);
		V("mech3", () => NPC.downedMechBoss3);
		V("plantera", () => NPC.downedPlantBoss);
		V("golem", () => NPC.downedGolemBoss);
		V("fishron", () => NPC.downedFishron);
		V("eol", () => NPC.downedEmpressOfLight);
		V("cultist", () => NPC.downedAncientCultist);
		V("moonlord", () => NPC.downedMoonlord);
		if (!StandLevels.Calamity) return;
		Type t = null;
		if (ModLoader.TryGetMod("CalamityMod", out Mod calMod)) t = calMod.Code?.GetType("CalamityMod.DownedBossSystem");
		if (t == null) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: DownedBossSystem not found"); return; }
		Func<bool> P(string prop)
		{
			var pi = t.GetProperty(prop, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
			if (pi == null) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: missing " + prop); return () => false; }
			return () => { try { return (bool)pi.GetValue(null); } catch { return false; } };
		}
		V("desertscourge", P("downedDesertScourge"));
		V("crabulon", P("downedCrabulon"));
		var hm = P("downedHiveMind"); var pf = P("downedPerforator");
		V("calevil", () => hm() || pf());
		V("slimegod", P("downedSlimeGod"));
		V("cryogen", P("downedCryogen"));
		V("aquaticscourge", P("downedAquaticScourge"));
		V("brimstone", P("downedBrimstoneElemental"));
		V("calclone", P("downedCalamitasClone"));
		V("leviathan", P("downedLeviathan"));
		V("aureus", P("downedAstrumAureus"));
		V("plaguebringer", P("downedPlaguebringer"));
		V("ravager", P("downedRavager"));
		V("deus", P("downedAstrumDeus"));
		V("guardians", P("downedGuardians"));
		V("dragonfolly", P("downedDragonfolly"));
		V("providence", P("downedProvidence"));
		V("stormweaver", P("downedStormWeaver"));
		V("ceaselessvoid", P("downedCeaselessVoid"));
		V("signus", P("downedSignus"));
		V("polterghast", P("downedPolterghast"));
		V("oldduke", P("downedBoomerDuke"));
		V("dog", P("downedDoG"));
		V("yharon", P("downedYharon"));
		V("exo", P("downedExoMechs"));
		V("scal", P("downedCalamitas"));
	}

	public override void OnWorldLoad() => prev = null;
	public override void OnWorldUnload() { prev = null; BossTracker.ClearContrib(); }

	public override void PostUpdateEverything()
	{
		if (Main.gameMenu || flags.Count == 0 || !Net.Authority) return;
		if (prev == null || prev.Length != flags.Count)
		{
			prev = new bool[flags.Count];
			for (int i = 0; i < flags.Count; i++) prev[i] = flags[i].get();
			return;
		}
		for (int i = 0; i < flags.Count; i++)
		{
			bool now = flags[i].get();
			if (now && !prev[i]) BossTracker.Award(flags[i].tag);
			prev[i] = now;
		}
	}
}
