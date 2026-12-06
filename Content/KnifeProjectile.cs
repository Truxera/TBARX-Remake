using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public class KnifeProjectile : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/TheWorld/Knife";
	const int FlyTicks = 6;
	const int RingExtraTicks = 4;
	int Fly => FlyTicks + RingExtraTicks * (int)Projectile.ai[1];

	public override void SetDefaults()
	{
		Projectile.width = 10;
		Projectile.height = 10;
		Projectile.friendly = true;
		Projectile.DamageType = DamageClass.Summon;
		Projectile.penetrate = 1;
		Projectile.timeLeft = 260;
		Projectile.tileCollide = true;
		Projectile.ignoreWater = true;
	}

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => StandFlask.OnSummonProjHit(Projectile, target);

	public override void AI()
	{
		if (Projectile.ai[0] == 0f)
		{
			Projectile.localAI[1] = Projectile.velocity.ToRotation();
			Player o = Main.player[Projectile.owner];
			var dc = o.GetModPlayer<StandPlayer>().DmgClassFor(StandId.TheWorld);
			Projectile.DamageType = dc;
			Projectile.minion = dc == DamageClass.Summon;
			Projectile.CritChance = dc == DamageClass.Summon ? 0 : (int)o.GetTotalCritChance(dc);
		}
		bool frozen = TimeStopSystem.Frozen;
		if (Projectile.ai[0] < Fly)
		{
			Projectile.ai[0]++;
		}
		else if (frozen)
		{
			Projectile.velocity = Vector2.Zero;
			Projectile.timeLeft = System.Math.Max(Projectile.timeLeft, 150);
		}
		else
		{
			NPC best = null; float bd = 1100f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || !n.CanBeChasedBy(Projectile)) continue;
				float d = Vector2.Distance(Projectile.Center, n.Center);
				if (d < bd) { bd = d; best = n; }
			}
			Vector2 v = Projectile.velocity;
			if (v.LengthSquared() < 1f) v = Projectile.localAI[1].ToRotationVector2() * 6f;
			float ang = v.ToRotation();
			if (best != null) ang = ang.AngleTowards((best.Center - Projectile.Center).ToRotation(), StandLevels.KnifeTurnRate);
			Projectile.velocity = ang.ToRotationVector2() * System.Math.Min(19f, v.Length() + 1.5f);
			if (Main.rand.NextBool(3))
				Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.GoldCoin, 0f, 0f, 150, default, 0.8f);
		}

		if (Projectile.velocity.LengthSquared() > 0.01f)
			Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
		else if (Projectile.localAI[0] == 0f)
			Projectile.rotation = Projectile.localAI[1] + MathHelper.PiOver2;
	}
}
