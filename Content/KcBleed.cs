using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public class KcBleed : GlobalNPC
{
	public override bool InstancePerEntity => true;
	public int Ticks, Damage, Owner = -1, Sec;
	public const int Duration = 360;
	public const float Pct = 0.10f;

	public static void Apply(NPC n, int dmg, int owner, bool send = true)
	{
		if (n == null || !n.active || dmg <= 0) return;
		var g = n.GetGlobalNPC<KcBleed>();
		if (g.Ticks <= 0) g.Sec = 0;
		if (g.Ticks <= 0 || dmg > g.Damage || g.Owner < 0 || !Main.player[g.Owner].active) { g.Damage = dmg; g.Owner = owner; }
		g.Ticks = Duration;
		n.AddBuff(ModContent.BuffType<KcBleedBuff>(), Duration, true);
		if (send) Net.SendBleed(n.whoAmI, dmg, owner);
	}

	public override void PostAI(NPC npc)
	{
		if (Ticks <= 0) return;
		if (--Ticks <= 0) { Damage = 0; Owner = -1; return; }
		if (++Sec >= 60)
		{
			Sec = 0;
			if (Owner == Main.myPlayer && Owner >= 0 && Main.player[Owner].active && !Main.player[Owner].dead) BleedHit(npc, Main.player[Owner]);
		}
		if (Main.dedServ) return;
		if (Main.rand.NextBool(4))
		{
			Vector2 at = new(Main.rand.NextFloat(npc.Left.X + 4f, npc.Right.X - 4f), Main.rand.NextFloat(npc.Top.Y + npc.height * 0.2f, npc.Center.Y));
			Dust d = Dust.NewDustPerfect(at, DustID.Blood, new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), Main.rand.NextFloat(0.5f, 1.5f)), 0, default, Main.rand.NextFloat(1f, 1.4f)); TimeStopWorldFx.Mark(d);
		}
	}

	void BleedHit(NPC npc, Player o)
	{
		if (!npc.active || npc.friendly || npc.dontTakeDamage || Damage <= 0) return;
		var dc = o.GetModPlayer<StandPlayer>().DmgClassFor(StandId.KingCrimson);
		var mods = npc.GetIncomingStrikeModifiers(dc, 0);
		mods.DefenseEffectiveness *= 0f;
		mods.DisableCrit();
		mods.Knockback *= 0f;
		var hit = mods.ToHitInfo(Damage, false, 0f, false, o.luck);
		var snd = npc.HitSound;
		npc.HitSound = null;
		try { DamageColor.Strike(o, npc, hit); }
		finally { npc.HitSound = snd; }
		if (Main.dedServ) return;
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(npc.Center + Main.rand.NextVector2Circular(npc.width * 0.35f, npc.height * 0.35f), DustID.Blood, Main.rand.NextVector2Circular(2.5f, 2.5f), 0, default, 1.5f); TimeStopWorldFx.Mark(d);
		}
	}

	public override void PostDraw(NPC npc, SpriteBatch sb, Vector2 screenPos, Color drawColor)
	{
		if (Ticks <= 0) return;
		Texture2D ic = ModContent.Request<Texture2D>("TBARX/Assets/Stands/KingCrimson/BleedKingDebuff").Value;
		float a = Math.Min(1f, Ticks / 30f);
		bool burn = npc.GetGlobalNPC<MagiBurn>().Ticks > 0;
		Vector2 at = new Vector2(npc.Center.X + (burn ? 14f : 0f), npc.Top.Y - 18f + npc.gfxOffY) - screenPos;
		float pulse = 1f + 0.08f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 7f + npc.whoAmI);
		sb.Draw(ic, at, null, new Color(255, 40, 60, 0) * (0.5f * a), 0f, ic.Size() / 2f, 0.7f * pulse * 1.25f, SpriteEffects.None, 0f);
		sb.Draw(ic, at, null, Color.White * a, 0f, ic.Size() / 2f, 0.7f * pulse, SpriteEffects.None, 0f);
	}

	public override void DrawEffects(NPC npc, ref Color drawColor)
	{
		if (Ticks <= 0) return;
		drawColor = Color.Lerp(drawColor, new Color(255, 90, 100, drawColor.A), 0.2f);
	}
}

public class KcBleedBuff : ModBuff
{
	public override string Texture => "TBARX/Assets/Stands/KingCrimson/BleedKingDebuff";
	public override void SetStaticDefaults() { Main.debuff[Type] = true; Main.buffNoSave[Type] = true; }
}
