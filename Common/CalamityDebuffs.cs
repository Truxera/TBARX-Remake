using System;
using Terraria;
using Terraria.ModLoader;
using TBARX.Content;

namespace TBARX.Common;

public class CalamityDebuffs : ModSystem
{
	public override void PostSetupContent()
	{
		if (!ModLoader.TryGetMod("CalamityMod", out Mod cal)) return;
		try
		{
			cal.Call("RegisterDebuff", "TBARX/Assets/Stands/MagiciansRed/MagiBurn", (Predicate<NPC>)(n => n.GetGlobalNPC<MagiBurn>().Ticks > 0));
			cal.Call("RegisterDebuff", "TBARX/Assets/Stands/KingCrimson/BleedKingDebuff", (Predicate<NPC>)(n => n.GetGlobalNPC<KcBleed>().Ticks > 0));
		}
		catch (Exception e)
		{
			Mod.Logger.Warn("Could not register stand debuffs in Calamity's debuff display: " + e.Message);
		}
	}
}
