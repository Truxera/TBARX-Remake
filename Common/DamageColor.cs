using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace TBARX.Common;

public static class DamageColor
{
	static bool looked;
	static MethodInfo check;
	static FieldInfo cfgInstance;
	static PropertyInfo changeColor;

	static void Look()
	{
		looked = true;
		try
		{
			if (!ModLoader.TryGetMod("ColoredDamageTypes", out Mod m)) return;
			Assembly asm = m.Code;
			check = asm.GetType("ColoredDamageTypes.DamageTypes")?.GetMethod("CheckDamageColor", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
			Type cfg = asm.GetType("ColoredDamageTypes.Config");
			cfgInstance = cfg?.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
			changeColor = cfg?.GetProperty("ChangeDamageColor");
		}
		catch { check = null; }
	}

	public static void Strike(Player o, NPC n, NPC.HitInfo hit)
	{
		o.StrikeNPCDirect(n, hit);
		if (Main.dedServ) return;
		if (!looked) Look();
		if (check == null) return;
		try
		{
			object cfg = cfgInstance?.GetValue(null);
			if (cfg != null && changeColor != null && changeColor.GetValue(cfg) is bool on && !on) return;
			var ps = check.GetParameters();
			object[] args = new object[ps.Length];
			bool usedCrit = false;
			for (int i = 0; i < ps.Length; i++)
			{
				Type t = ps[i].ParameterType;
				if (typeof(DamageClass).IsAssignableFrom(t)) args[i] = hit.DamageType ?? DamageClass.Generic;
				else if (t == typeof(bool)) { args[i] = !usedCrit && hit.Crit; usedCrit = true; }
				else args[i] = t.IsValueType ? Activator.CreateInstance(t) : null;
			}
			if (check.Invoke(null, args) is not Color c) return;
			for (int i = 0; i < Main.maxCombatText; i++)
			{
				CombatText ct = Main.combatText[i];
				if (!ct.active || ct.lifeTime < 50) continue;
				if (ct.color != CombatText.DamagedHostile && ct.color != CombatText.DamagedHostileCrit) continue;
				if (Vector2.Distance(ct.position, n.Center) > Math.Max(n.width, n.height) + 120f) continue;
				ct.color = c;
			}
		}
		catch { check = null; }
	}
}
