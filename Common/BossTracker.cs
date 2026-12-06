using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Content;

namespace TBARX.Common;

public class BossTracker : GlobalNPC
{
	static readonly Dictionary<string, bool[]> contrib = new();
	static Dictionary<int, List<string>> typeTags;

	static Dictionary<int, List<string>> TypeTags()
	{
		if (typeTags != null && typeTags.Count > 0) return typeTags;
		typeTags = new();
		void Map(int type, string tag) { if (type <= 0) return; if (!typeTags.TryGetValue(type, out var l)) typeTags[type] = l = new(); if (!l.Contains(tag)) l.Add(tag); }
		foreach (var d in Progression.List) foreach (var g in d.KillGroups) foreach (int t in g) Map(t, d.Tag);
		Map(NPCID.TheDestroyer, "mech1"); Map(NPCID.TheDestroyerBody, "mech1"); Map(NPCID.TheDestroyerTail, "mech1");
		Map(NPCID.Retinazer, "mech2"); Map(NPCID.Spazmatism, "mech2"); Map(NPCID.SkeletronPrime, "mech3");
		Map(NPCID.MoonLordHead, "moonlord"); Map(NPCID.MoonLordHand, "moonlord");
		return typeTags;
	}

	static void Note(NPC npc)
	{
		if (!TypeTags().TryGetValue(npc.type, out var tags)) return;
		foreach (string tag in tags)
		{
			if (!contrib.TryGetValue(tag, out var who)) contrib[tag] = who = new bool[Main.maxPlayers];
			for (int i = 0; i < Main.maxPlayers; i++) if (npc.playerInteraction[i]) who[i] = true;
		}
	}

	public override void PostAI(NPC npc) { if (Net.Authority) Note(npc); }

	public static void Award(string key)
	{
		if (!Net.Authority) return;
		contrib.TryGetValue(key, out var who);
		bool any = false;
		if (who != null) foreach (bool b in who) any |= b;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player p = Main.player[i];
			if (!p.active || (any && !who[i])) continue;
			if (Main.netMode == NetmodeID.SinglePlayer) { if (i == Main.myPlayer) ReceiveAward(key); }
			else { var pk = Net.Packet(Msg.AwardTag); pk.Write(key); pk.Send(i); }
		}
		contrib.Remove(key);
	}

	public static void ReceiveAward(string key)
	{
		var sp = Main.LocalPlayer.GetModPlayer<StandPlayer>();
		int before = sp.Level;
		if (sp.Kills.Add(key) && sp.Level > before)
			Main.NewText(Loc.T("Messages.StandStronger", sp.Level, StandLevels.MaxLevel), 120, 255, 160);
	}

	public static void ClearContrib() { contrib.Clear(); }

	static bool OthersAlive(NPC self, params int[] types)
	{
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (n.active && n.whoAmI != self.whoAmI && System.Array.IndexOf(types, n.type) >= 0) return true;
		}
		return false;
	}

	static bool OthersAlive(NPC self, int[] types, bool _)
	{
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (n.active && n.whoAmI != self.whoAmI && n.life > 0 && System.Array.IndexOf(types, n.type) >= 0) return true;
		}
		return false;
	}

	public override void OnKill(NPC npc)
	{
		if (!Net.Authority) return;
		Note(npc);
		foreach (var d in Progression.List)
			foreach (var g in d.KillGroups)
				if (g.Length > 0 && System.Array.IndexOf(g, npc.type) >= 0 && npc.type > 0 && !OthersAlive(npc, g, true)) Award(d.Tag);
		switch (npc.type)
		{
			case NPCID.SkeletronPrime: Award("mech3"); break;
			case NPCID.Retinazer:
			case NPCID.Spazmatism:
				if (!OthersAlive(npc, NPCID.Retinazer, NPCID.Spazmatism)) Award("mech2");
				break;
			case NPCID.TheDestroyer:
			case NPCID.TheDestroyerBody:
			case NPCID.TheDestroyerTail:
				if (!OthersAlive(npc, NPCID.TheDestroyer, NPCID.TheDestroyerBody, NPCID.TheDestroyerTail)) Award("mech1");
				break;
		}
	}

	public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) =>
		!TimeStopSystem.Frozen && !target.GetModPlayer<StandPlayer>().Skipping;

	public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
	{
		if (TimeStopSystem.Frozen) maxSpawns = 0;
	}
}
