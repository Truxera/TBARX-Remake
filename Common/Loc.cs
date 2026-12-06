using Terraria.Localization;

namespace TBARX.Common;

public static class Loc
{
	public static string T(string key, params object[] args) => Language.GetTextValue("Mods.TBARX." + key, args);

	public static string StandName(StandId id) => T("Stands." + id);

	public static (string skill1, string skill2) SkillNames(StandId id) => id switch
	{
		StandId.StarPlatinum or StandId.TheWorld or StandId.KingCrimson or StandId.HierophantGreen or StandId.SilverChariot or StandId.MagiciansRed => (T($"Skills.{id}.Skill1"), T($"Skills.{id}.Skill2")),
		_ => (T("Skills.Generic.Skill1"), T("Skills.Generic.Skill2"))
	};

	public static string[] CheckNames()
	{
		var l = Progression.List;
		var r = new string[l.Count];
		for (int i = 0; i < r.Length; i++) r[i] = l[i].Name();
		return r;
	}
}
