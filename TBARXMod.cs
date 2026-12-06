using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX;

public class TBARXMod : Mod
{
	public override void Load()
	{
		StandKeys.Register(this);
		StandLevels.Calamity = ModLoader.HasMod("CalamityMod");
		StandLevels.MaxLevelValue = StandLevels.Calamity ? 49 : 17;
	}

	public override void HandlePacket(System.IO.BinaryReader reader, int whoAmI) => Net.Handle(reader, whoAmI);

	public override void Unload()
	{
		StandKeys.Unload();
		StandLevels.Calamity = false;
	}
}
