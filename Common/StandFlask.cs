using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Content;

namespace TBARX.Common;

public static class StandFlask
{
	public static bool Counts(StandDmg d) => d == StandDmg.Melee || d == StandDmg.Summon || d == StandDmg.Rogue;

	public static void Apply(Player o, NPC n)
	{
		if (o == null || n == null || !n.active) return;
		switch (o.meleeEnchant)
		{
			case 1: n.AddBuff(BuffID.Venom, 60 * Main.rand.Next(5, 10)); break;
			case 2: n.AddBuff(BuffID.CursedInferno, 60 * Main.rand.Next(3, 7)); break;
			case 3: n.AddBuff(BuffID.OnFire, 60 * Main.rand.Next(3, 7)); break;
			case 4: n.AddBuff(BuffID.Midas, 120); break;
			case 5: n.AddBuff(BuffID.Ichor, 60 * Main.rand.Next(10, 20)); break;
			case 6: n.AddBuff(BuffID.Confused, 60 * Main.rand.Next(1, 4)); break;
			case 8: n.AddBuff(BuffID.Poisoned, 60 * Main.rand.Next(5, 10)); break;
		}
		ApplyCalamity(o, n);
	}

	static bool calLooked;
	static ModPlayer calTemplate;
	static FieldInfo fCrumbling, fBrimstone, fHoly;
	static MethodInfo inflict246;
	static int buffCrumbling = -1, buffBrimstone = -1, buffHoly = -1;

	static void LookCalamity()
	{
		calLooked = true;
		if (!ModLoader.TryGetMod("CalamityMod", out Mod cal) || !ModContent.TryFind<ModPlayer>("CalamityMod", "CalamityPlayer", out calTemplate)) return;
		const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
		var t = calTemplate.GetType();
		fCrumbling = t.GetField("flaskCrumbling", F); fBrimstone = t.GetField("flaskBrimstone", F); fHoly = t.GetField("flaskHoly", F);
		inflict246 = cal.Code?.GetType("CalamityMod.CalamityUtils")?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
			.FirstOrDefault(m => m.Name == "Inflict246DebuffsNPC" && m.GetParameters().Length >= 2 && m.GetParameters()[0].ParameterType == typeof(NPC) && m.GetParameters()[1].ParameterType == typeof(int));
		if (ModContent.TryFind<ModBuff>("CalamityMod", "Crumbling", out var b1)) buffCrumbling = b1.Type;
		if (ModContent.TryFind<ModBuff>("CalamityMod", "BrimstoneFlames", out var b2)) buffBrimstone = b2.Type;
		if (ModContent.TryFind<ModBuff>("CalamityMod", "HolyFlames", out var b3)) buffHoly = b3.Type;
		if (fCrumbling == null || fBrimstone == null || fHoly == null) ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: flask fields not found, Calamity flasks won't apply to Stands");
	}

	static bool Flag(FieldInfo f, ModPlayer cp) => f != null && f.GetValue(cp) is bool v && v;

	static void Inflict246(NPC n, int buff)
	{
		if (buff < 0) return;
		if (inflict246 != null)
		{
			var ps = inflict246.GetParameters();
			var args = new object[ps.Length];
			args[0] = n; args[1] = buff;
			for (int i = 2; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType.IsValueType ? System.Activator.CreateInstance(ps[i].ParameterType) : null);
			try { inflict246.Invoke(null, args); return; } catch { }
		}
		int r = Main.rand.Next(4);
		n.AddBuff(buff, 60 * (r == 0 ? 6 : r == 1 ? 4 : 2));
	}

	static void ApplyCalamity(Player o, NPC n)
	{
		if (!StandLevels.Calamity) return;
		if (!calLooked) LookCalamity();
		if (calTemplate == null) return;
		var cp = o.ModPlayers[calTemplate.Index];
		if (Flag(fCrumbling, cp)) Inflict246(n, buffCrumbling);
		if (Flag(fBrimstone, cp)) Inflict246(n, buffBrimstone);
		if (Flag(fHoly, cp) && buffHoly >= 0) n.AddBuff(buffHoly, 180);
	}

	public static void OnSkillHit(Player o, StandId id, NPC n)
	{
		if (o.whoAmI == Main.myPlayer && Counts(o.GetModPlayer<StandPlayer>().DmgFor(id))) Apply(o, n);
	}

	public static void OnSummonProjHit(Projectile p, NPC n)
	{
		if (p.owner == Main.myPlayer && p.DamageType == DamageClass.Summon) Apply(Main.player[p.owner], n);
	}
}
