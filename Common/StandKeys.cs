using Microsoft.Xna.Framework.Input;
using Terraria.ModLoader;

namespace TBARX.Common;

public static class StandKeys
{
	public static ModKeybind Summon, Skill1, Skill2, Archive;

	public static void Register(Mod mod)
	{
		Summon = KeybindLoader.RegisterKeybind(mod, "SummonStand", Keys.None);
		Skill1 = KeybindLoader.RegisterKeybind(mod, "StandSkill1", Keys.None);
		Skill2 = KeybindLoader.RegisterKeybind(mod, "StandSkill2", Keys.None);
		Archive = KeybindLoader.RegisterKeybind(mod, "StandArchive", Keys.None);
	}

	public static void Unload() { Summon = Skill1 = Skill2 = Archive = null; }
}
