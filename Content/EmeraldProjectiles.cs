using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

static class EmeraldDamage
{
	public static void Apply(Projectile p)
	{
		Player o = Main.player[p.owner];
		var dc = o.GetModPlayer<StandPlayer>().DmgClassFor(StandId.HierophantGreen);
		p.DamageType = dc;
		p.CritChance = (int)o.GetTotalCritChance(dc);
	}
}

public class EmeraldShardProjectile : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/HierophantGreen/EmeraldShard";

	public override void SetStaticDefaults()
	{
		Main.projFrames[Type] = 4;
		ProjectileID.Sets.TrailCacheLength[Type] = 7;
		ProjectileID.Sets.TrailingMode[Type] = 2;
	}

	public override void SetDefaults()
	{
		Projectile.width = 8;
		Projectile.height = 8;
		Projectile.friendly = true;
		Projectile.DamageType = DamageClass.Ranged;
		Projectile.penetrate = 1;
		Projectile.timeLeft = 150;
		Projectile.extraUpdates = 1;
		Projectile.tileCollide = true;
		Projectile.ignoreWater = true;
		Projectile.usesLocalNPCImmunity = true;
		Projectile.localNPCHitCooldown = -1;
	}

	public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
	{
		EmeraldDamage.Apply(Projectile);
		Projectile.localAI[1] = Main.rand.NextFloat(MathHelper.TwoPi);
		if (Main.dedServ || !Main.rand.NextBool(2)) return;
		Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, Projectile.velocity.RotatedByRandom(0.4f) * 0.15f, 0, new Color(120, 255, 170), 0.6f); TimeStopWorldFx.Mark(d);
		d.noGravity = true;
	}

	public override void AI()
	{
		Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.Pi;
		if (++Projectile.frameCounter >= 4) { Projectile.frameCounter = 0; Projectile.frame = (Projectile.frame + 1) % 4; }
		Projectile.localAI[0]++;
		Lighting.AddLight(Projectile.Center, 0.08f, 0.35f, 0.18f);
		if (bounceFlash > 0) bounceFlash--;
		ThreadBounce();
		if (Projectile.owner != Main.myPlayer && Projectile.ai[1] > seenBounces) { seenBounces = (int)Projectile.ai[1]; BounceFx(lastVel); }
		lastVel = Projectile.velocity;
		if (Main.dedServ) return;
		if (Main.rand.NextBool(6))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, -Projectile.velocity * 0.1f, 120, default, 0.6f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (Main.rand.NextBool(14))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(3f, 3f), DustID.FireworksRGB, Projectile.velocity.RotatedByRandom(0.5f) * 0.05f, 0, Color.Lerp(new Color(80, 255, 160), Color.White, Main.rand.NextFloat(0.6f)), 0.45f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	const int FirstBounce = 40, BounceGap = 30, MaxBounces = 3;
	const float BounceChance = 0.5f;

	void ThreadBounce()
	{
		float t = Projectile.localAI[0];
		if (Projectile.owner != Main.myPlayer || Projectile.ai[1] >= MaxBounces || t < FirstBounce || (t - FirstBounce) % BounceGap != 0) return;
		if (!Main.rand.NextBool((int)(1f / BounceChance))) return;
		NPC best = null; float bd = 640f;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active || !n.CanBeChasedBy(Projectile)) continue;
			float d = Vector2.Distance(n.Center, Projectile.Center);
			if (d < bd && Collision.CanHitLine(Projectile.Center, 1, 1, n.Center, 1, 1)) { bd = d; best = n; }
		}
		if (best == null) return;
		float speed = Projectile.velocity.Length();
		Vector2 aim = best.Center + best.velocity * (bd / Math.Max(1f, speed) / 2f) - Projectile.Center;
		Vector2 old = Projectile.velocity;
		Projectile.velocity = aim.SafeNormalize(Vector2.UnitX).RotatedBy(Main.rand.NextFloat(-0.12f, 0.12f)) * speed;
		Projectile.ai[1]++;
		Projectile.netUpdate = true;
		BounceFx(old);
	}

	void BounceFx(Vector2 oldVel)
	{
		bounceFlash = 14;
		bounceAt = Projectile.Center;
		bounceRot = (Projectile.velocity.SafeNormalize(Vector2.UnitX) - oldVel.SafeNormalize(Vector2.UnitX)).ToRotation() + MathHelper.PiOver2;
		if (Main.dedServ) return;
		for (int i = 0; i < 6; i++)
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, Main.rand.NextVector2Circular(2.5f, 2.5f), 0, Color.Lerp(new Color(80, 255, 160), Color.White, Main.rand.NextFloat(0.5f)), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (Main.GameUpdateCount - lastBounceSound >= 6)
		{
			lastBounceSound = Main.GameUpdateCount;
			Terraria.Audio.SoundEngine.PlaySound(SoundID.Item101 with { Volume = 0.22f, Pitch = 0.5f, MaxInstances = 4 }, Projectile.Center);
		}
	}
	int bounceFlash, seenBounces; Vector2 bounceAt, lastVel; float bounceRot;
	static uint lastBounceSound;

	public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.ArmorPenetration += StandLevels.ArmorPen(Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level);

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < 5; i++)
		{
			Vector2 v = (-Projectile.velocity).RotatedByRandom(0.9f) * Main.rand.NextFloat(0.15f, 0.35f);
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, v, 0, Color.Lerp(new Color(60, 255, 140), Color.White, Main.rand.NextFloat(0.4f)), 0.8f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public override void OnKill(int timeLeft)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < 4; i++)
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, Main.rand.NextVector2Circular(2f, 2f), 80, default, 0.8f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public override bool PreDraw(ref Color lightColor)
	{
		if (bounceFlash > 0)
		{
			Texture2D px0 = TextureAssets.MagicPixel.Value;
			float f = bounceFlash / 14f;
			Vector2 bp = bounceAt - Main.screenPosition;
			Main.EntitySpriteDraw(px0, bp, new Rectangle(0, 0, 1, 1), new Color(60, 255, 150, 0) * (0.45f * f), bounceRot, new Vector2(0.5f, 0.5f), new Vector2(56f * (1.2f - 0.2f * f), 3f), SpriteEffects.None, 0);
			Main.EntitySpriteDraw(px0, bp, new Rectangle(0, 0, 1, 1), new Color(200, 255, 220, 0) * (0.9f * f), bounceRot, new Vector2(0.5f, 0.5f), new Vector2(46f, 1f), SpriteEffects.None, 0);
		}
		Texture2D t = TextureAssets.Projectile[Type].Value;
		int fh = t.Height / 4;
		Rectangle src = new(0, Projectile.frame * fh, t.Width, fh);
		Vector2 pos = Projectile.Center - Main.screenPosition;
		Texture2D px = TextureAssets.MagicPixel.Value;
		Vector2 tail = Projectile.oldPos[Projectile.oldPos.Length - 1];
		if (tail != Vector2.Zero)
		{
			Vector2 a = tail + Projectile.Size / 2f - Main.screenPosition, dir = pos - a;
			float len = dir.Length();
			if (len > 2f)
			{
				float rot = dir.ToRotation();
				Rectangle one = new(0, 0, 1, 1);
				Main.EntitySpriteDraw(px, a, one, new Color(40, 220, 120, 0) * 0.35f, rot, new Vector2(0f, 0.5f), new Vector2(len, 5f), SpriteEffects.None, 0);
				Main.EntitySpriteDraw(px, a + dir * 0.35f, one, new Color(170, 255, 210, 0) * 0.7f, rot, new Vector2(0f, 0.5f), new Vector2(len * 0.65f, 1.5f), SpriteEffects.None, 0);
			}
		}
		for (int k = Projectile.oldPos.Length - 1; k >= 1; k--)
		{
			if (Projectile.oldPos[k] == Vector2.Zero) continue;
			float f = 1f - k / (float)Projectile.oldPos.Length;
			Color tc = new Color(60, 255, 150, 0) * (0.5f * f);
			Main.EntitySpriteDraw(t, Projectile.oldPos[k] + Projectile.Size / 2f - Main.screenPosition, src, tc, Projectile.oldRot[k], src.Size() / 2f, 0.6f + 0.5f * f, SpriteEffects.None, 0);
		}
		float pulse = 0.5f + 0.5f * (float)System.Math.Sin(Projectile.localAI[0] * 0.35f + Projectile.localAI[1]);
		Color glow = new Color(60, 255, 140, 0) * (0.35f + 0.25f * pulse);
		Main.EntitySpriteDraw(t, pos, src, glow, Projectile.rotation, src.Size() / 2f, 1.35f + 0.25f * pulse, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(t, pos, src, Color.White, Projectile.rotation, src.Size() / 2f, 1f, SpriteEffects.None, 0);
		float tw = (float)System.Math.Pow(pulse, 3);
		if (tw > 0.15f)
		{
			Rectangle one = new(0, 0, 1, 1);
			Color sc = new Color(210, 255, 225, 0) * (0.8f * tw);
			float sr = Projectile.localAI[0] * 0.08f, sl = 4f + 6f * tw;
			for (int k = 0; k < 2; k++)
				Main.EntitySpriteDraw(px, pos, one, sc, sr + k * MathHelper.PiOver2, new Vector2(0.5f, 0.5f), new Vector2(sl * 2f, 1.2f), SpriteEffects.None, 0);
		}
		return false;
	}
}

public class SharpEmeraldProjectile : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/HierophantGreen/SharpEmerald";

	public override void SetStaticDefaults()
	{
		ProjectileID.Sets.TrailCacheLength[Type] = 12;
		ProjectileID.Sets.TrailingMode[Type] = 2;
	}

	public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.ArmorPenetration += StandLevels.ArmorPen(Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level);

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < 16; i++)
		{
			Vector2 v = (i / 16f * MathHelper.TwoPi).ToRotationVector2() * Main.rand.NextFloat(3f, 5f);
			Dust d = Dust.NewDustPerfect(target.Center, DustID.FireworksRGB, v, 0, Color.Lerp(new Color(60, 255, 150), Color.White, Main.rand.NextFloat(0.5f)), 1.1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		Lighting.AddLight(target.Center, 0.2f, 0.9f, 0.5f);
	}

	public override void SetDefaults()
	{
		Projectile.width = 14;
		Projectile.height = 14;
		Projectile.friendly = true;
		Projectile.DamageType = DamageClass.Ranged;
		Projectile.penetrate = 1;
		Projectile.timeLeft = 240;
		Projectile.extraUpdates = 1;
		Projectile.tileCollide = false;
		Projectile.ignoreWater = true;
		Projectile.usesLocalNPCImmunity = true;
		Projectile.localNPCHitCooldown = -1;
	}

	public override void OnSpawn(Terraria.DataStructures.IEntitySource source) => EmeraldDamage.Apply(Projectile);

	NPC Target()
	{
		int i = (int)Projectile.ai[0];
		if (i >= 0 && i < Main.maxNPCs && Main.npc[i].active && Main.npc[i].CanBeChasedBy(Projectile)) return Main.npc[i];
		NPC best = null; float bd = 900f;
		for (int k = 0; k < Main.maxNPCs; k++)
		{
			NPC n = Main.npc[k];
			if (!n.active || !n.CanBeChasedBy(Projectile)) continue;
			float d = Vector2.Distance(n.Center, Projectile.Center);
			if (d < bd) { bd = d; best = n; }
		}
		if (best != null) Projectile.ai[0] = best.whoAmI;
		return best;
	}

	public override void AI()
	{
		NPC t = Target();
		float speed = 14f;
		if (t != null)
		{
			Vector2 want = Vector2.Normalize(t.Center - Projectile.Center) * speed;
			Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.12f);
			if (Projectile.velocity.LengthSquared() > 0.01f) Projectile.velocity = Vector2.Normalize(Projectile.velocity) * speed;
		}
		Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
		Lighting.AddLight(Projectile.Center, 0.1f, 0.45f, 0.25f);
		if (!Main.dedServ && Main.rand.NextBool(2))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, -Projectile.velocity * 0.15f, 60, default, 1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (!Main.dedServ && Main.rand.NextBool(3))
		{
			Vector2 off = (Main.GlobalTimeWrappedHourly * 12f + Main.rand.NextFloat(MathHelper.TwoPi)).ToRotationVector2() * 12f;
			Dust d = Dust.NewDustPerfect(Projectile.Center + off, DustID.FireworksRGB, Projectile.velocity * 0.3f, 0, new Color(150, 255, 200), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public override void OnKill(int timeLeft)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < 12; i++)
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.GemEmerald, Main.rand.NextVector2Circular(4f, 4f), 40, default, 1.2f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public override bool PreDraw(ref Color lightColor)
	{
		Texture2D t = TextureAssets.Projectile[Type].Value;
		Vector2 pos = Projectile.Center - Main.screenPosition;
		float pulse = 1f + 0.12f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 14f);
		for (int k = Projectile.oldPos.Length - 1; k >= 1; k--)
		{
			if (Projectile.oldPos[k] == Vector2.Zero) continue;
			float f = 1f - k / (float)Projectile.oldPos.Length;
			Color tc = new Color(60, 255, 150, 0) * (0.45f * f);
			Main.EntitySpriteDraw(t, Projectile.oldPos[k] + Projectile.Size / 2f - Main.screenPosition, null, tc, Projectile.oldRot[k], t.Size() / 2f, 0.5f + 0.6f * f, SpriteEffects.None, 0);
		}
		Color glow = new Color(60, 255, 150, 0) * 0.55f;
		Main.EntitySpriteDraw(t, pos, null, glow, Projectile.rotation, t.Size() / 2f, 1.5f * pulse, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(t, pos, null, Color.White, Projectile.rotation, t.Size() / 2f, 1f, SpriteEffects.None, 0);
		return false;
	}
}
