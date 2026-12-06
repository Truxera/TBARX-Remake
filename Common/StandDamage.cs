using System.Reflection;
using Terraria;
using Terraria.ModLoader;

namespace TBARX.Common;

public static class StandDamage
{
	static bool looked;
	static ModPlayer calTemplate;
	static FieldInfo fStealthDmg;
	static DamageClass rogue;

	static void Look()
	{
		looked = true;
		if (!ModContent.TryFind<ModPlayer>("CalamityMod", "CalamityPlayer", out calTemplate)) return;
		fStealthDmg = calTemplate.GetType().GetField("stealthDamage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
		ModContent.TryFind("CalamityMod", "RogueDamageClass", out rogue);
		if (fStealthDmg == null) ModContent.GetInstance<TBARXMod>().Logger.Warn("Calamity: stealthDamage not found, stealth damage may apply to Stands");
	}

	public static StatModifier Total(Player p, DamageClass dc)
	{
		StatModifier sm = p.GetTotalDamage(dc);
		if (!looked) Look();
		if (fStealthDmg == null || rogue == null || !dc.CountsAsClass(rogue)) return sm;
		if (fStealthDmg.GetValue(p.ModPlayers[calTemplate.Index]) is float s && s > 0f) sm -= s;
		return sm;
	}
}
