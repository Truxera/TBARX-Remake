using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion
{
	enum HgPhase { Off, BuffInto, BuffPose, SplashInto, SplashEnd }
	HgPhase hg;
	int sharpTicks, sharpTotal;
	int hgShots, hgLastFrame = -1;
	bool hgRush, hgRightHand, hgFired, hgInCombat;
	int hgRushCat;
	NPC hgTarget;

	public const float HgShotsPerSec = 60f / 18f;

	float HgRange(int lvl) => StandLevels.RangeTiles(lvl, Kit.MaxRangeTiles, Kit.MinRangeTiles) * 16f;

	public static float ShardBase(StandKit kit, int lvl) =>
		StandLevels.Dps(lvl) * kit.DamageMult * kit.AccuracyComp / HgShotsPerSec / StandLevels.ShardCount(lvl);

	int ShardDamage(Player owner, int lvl)
	{
		StatModifier sm = StandDamage.Total(owner, owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id));
		return Math.Max(1, (int)Math.Round(sm.ApplyTo(ShardBase(Kit, lvl))));
	}

	public int BigEmeraldDamage(Player owner, int lvl) => ShardDamage(owner, lvl) * 5;

	bool HgSkill1(StandPlayer sp, bool remote)
	{
		if (!remote && (sp.TpCooldown > 0 || sharpTicks > 0)) { sp.Deny(1); return false; }
		if (hg != HgPhase.Off || sp.FrozenInTime) return false;
		hg = HgPhase.BuffInto; hgInCombat = false;
		anim.Play(Kit.BuffInto);
		return true;
	}

	bool HgSkill2(StandPlayer sp, bool remote)
	{
		if (!remote && sp.TsCooldown > 0) { sp.Deny(2); return false; }
		if (hg != HgPhase.Off || sp.FrozenInTime) return false;
		hg = HgPhase.SplashInto; hgInCombat = false;
		anim.Play(Kit.SplashInto);
		return true;
	}

	void HgSkillState(Player owner, StandPlayer sp, int lvl)
	{
		facingRight = owner.direction > 0;
		MoveSoft(owner.Center + new Vector2(owner.direction * 30f, -10f), 0.2f);
		switch (hg)
		{
			case HgPhase.BuffInto:
				PlayOnce(Kit.BuffInto);
				EmeraldSwirl(0.5f);
				if (anim.Finished)
				{
					hg = HgPhase.BuffPose;
					anim.Play(Kit.BuffPose);
					Play(Kit.SndBuff, Kit.VolBuff);
					sharpTicks = sharpTotal = StandLevels.Ticks(StandLevels.SharpSeconds(lvl));
					EmeraldBurst(Projectile.Center, 34, 7f);
					if (!Main.dedServ)
						Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(Projectile.Center, Main.rand.NextVector2Unit(), 3f, 8f, 12, 1500f, "TBARX_HGSharp"));
				}
				break;
			case HgPhase.BuffPose:
				PlayOnce(Kit.BuffPose);
				if (anim.Finished) { hg = HgPhase.Off; anim.Play(Kit.Idle); }
				break;
			case HgPhase.SplashInto:
				PlayOnce(Kit.SplashInto);
				EmeraldSwirl(1f);
				if (anim.Finished)
				{
					hg = HgPhase.SplashEnd;
					anim.Play(Kit.SplashEnd);
					Play(Kit.SndSplash, Kit.VolSplash, true);
					if (Projectile.owner == Main.myPlayer)
						HierophantWeb.Spawn(owner.whoAmI, owner.Center, lvl, BigEmeraldDamage(owner, lvl), sp.DmgClassFor(Kit.Id));
					sp.SetTsCooldown(StandLevels.SplashCooldown(sp.Level));
					EmeraldBurst(owner.Center, 50, 10f);
					if (!Main.dedServ)
						Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(owner.Center, Main.rand.NextVector2Unit(), 5f, 10f, 18, 2000f, "TBARX_HG20m"));
				}
				break;
			case HgPhase.SplashEnd:
				PlayOnce(Kit.SplashEnd);
				if (anim.Finished) { hg = HgPhase.Off; anim.Play(Kit.Idle); }
				break;
		}
	}

	void HgTick(Player owner, StandPlayer sp, int lvl)
	{
		if (sharpTicks <= 0) return;
		sharpTicks--;
		if (!Main.dedServ && tickCount % 3 == 0)
		{
			float a = tickCount * 0.12f;
			for (int k = 0; k < 2; k++)
			{
				Vector2 off = (a + k * MathHelper.Pi).ToRotationVector2() * new Vector2(26f, 34f);
				Dust d = Dust.NewDustPerfect(Projectile.Center + off, DustID.GemEmerald, off.RotatedBy(MathHelper.PiOver2) * 0.04f, 80, default, 0.9f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		if (sharpTicks == 0) sp.SetTpCooldown(StandLevels.SharpCooldown(lvl));
	}

	void HgForceEnd(StandPlayer sp)
	{
		if (sharpTicks > 0) { sharpTicks = 0; sp.SetTpCooldown(StandLevels.SharpCooldown(sp.Level)); }
		hg = HgPhase.Off;
	}

	void RangedCombatOrIdle(Player owner, StandPlayer sp, int lvl)
	{
		MoveSoft(IdleSpot(owner) + new Vector2(0f, -6f), 0.14f);
		NPC t = FindTarget(owner, HgRange(lvl));
		if (t == null)
		{
			if (hgInCombat && (anim.Finished || hgRush || !IsShootSheet(anim.Sheet)))
			{
				hgInCombat = false; hgRush = false; hgShots = 0; curTarget = null;
				anim.Play(Kit.Idle);
			}
			if (!hgInCombat) { facingRight = owner.direction > 0; PlayIf(Kit.Idle); return; }
		}
		else
		{
			curTarget = hgTarget = t;
			if (!hgInCombat) { hgInCombat = true; hgRush = false; hgShots = 0; anim.Play(Kit.Idle); }
		}
		NPC aim = t ?? hgTarget;
		if (aim != null && aim.active && Math.Abs(aim.Center.X - Projectile.Center.X) > 4f) facingRight = aim.Center.X > Projectile.Center.X;
		Vector2 dir = aim != null && aim.active ? aim.Center - Projectile.Center : new Vector2(facingRight ? 1f : -1f, 0f);

		if (!hgRush)
		{
			if (!IsShootSheet(anim.Sheet) || anim.Finished)
			{
				if (hgShots >= 6 && t != null) { hgRush = true; hgLastFrame = -1; anim.Play(RushSheet(dir)); return; }
				if (t == null) return;
				anim.Play(ShootSheet(dir, hgRightHand));
				hgRightHand = !hgRightHand; hgFired = false;
			}
			if (!hgFired && anim.Frame >= anim.Sheet.HitFrame)
			{
				hgFired = true; hgShots++;
				if (aim != null && aim.active) FireVolley(owner, lvl, aim, false);
			}
		}
		else
		{
			if (t == null) return;
			Sheet rs = RushSheet(dir);
			if (!anim.Is(rs)) { anim.Play(rs); hgLastFrame = -1; }
			if (anim.Frame != hgLastFrame)
			{
				hgLastFrame = anim.Frame;
				if (anim.Frame % 2 == 1) FireVolley(owner, lvl, t, true);
			}
		}
	}

	bool IsShootSheet(Sheet s) => s != null && (s == Kit.ShootLU || s == Kit.ShootLF || s == Kit.ShootLD || s == Kit.ShootRU || s == Kit.ShootRF || s == Kit.ShootRD);

	Sheet ShootSheet(Vector2 dir, bool right)
	{
		float a = (float)Math.Atan2(dir.Y, Math.Abs(dir.X) + 0.001f);
		if (a < -0.45f) return right ? Kit.ShootRU : Kit.ShootLU;
		if (a > 0.45f) return right ? Kit.ShootRD : Kit.ShootLD;
		return right ? Kit.ShootRF : Kit.ShootLF;
	}

	Sheet RushSheet(Vector2 dir)
	{
		float a = (float)Math.Atan2(dir.Y, Math.Abs(dir.X) + 0.001f);
		if (hgRushCat == 0 && a < -0.55f) hgRushCat = 1;
		else if (hgRushCat == 1 && a > -0.3f) hgRushCat = 0;
		return hgRushCat == 1 ? Kit.RushU : Kit.RushD;
	}

	void FireVolley(Player owner, int lvl, NPC target, bool rush)
	{
		if (!Main.dedServ)
		{
			float v = (rush ? 0.12f : 0.2f) * StandSounds.Regional(Projectile.Center);
			if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item8 with { Volume = v, Pitch = 0.6f, PitchVariance = 0.2f, MaxInstances = 4 }, null);
		}
		if (!Main.dedServ)
			for (int i = 0; i < 3; i++)
			{
				Dust d = Dust.NewDustPerfect(HandPos(target), DustID.GemEmerald, Main.rand.NextVector2Circular(1.5f, 1.5f), 100, default, 0.8f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		if (Projectile.owner != Main.myPlayer) return;
		int n = StandLevels.ShardCount(lvl);
		if (rush) n = (int)Math.Ceiling(n * 1.5f);
		int baseN = n;
		if (sharpTicks > 0) n = (int)Math.Ceiling(n * StandLevels.SharpMult(lvl));
		int dmgFull = ShardDamage(owner, lvl);
		int dmg = Math.Max(1, (int)Math.Round(dmgFull * Kit.AutoMult));
		Vector2 from = HandPos(target);
		Vector2 baseDir = target.Center + target.velocity * 4f - from;
		if (baseDir.LengthSquared() < 1f) baseDir = new Vector2(facingRight ? 1f : -1f, 0f);
		baseDir.Normalize();
		int shard = ModContent.ProjectileType<EmeraldShardProjectile>();
		for (int i = 0; i < n; i++)
		{
			bool extra = i >= baseN;
			float spread = extra ? Main.rand.NextFloat(-0.55f, 0.55f) : Main.rand.NextFloat(-0.16f, 0.16f);
			Vector2 v = baseDir.RotatedBy(spread) * (extra ? Main.rand.NextFloat(10.5f, 16f) : Main.rand.NextFloat(12.5f, 15.5f));
			Vector2 at = from + Main.rand.NextVector2Circular(extra ? 9f : 5f, extra ? 9f : 5f);
			Projectile.NewProjectile(Projectile.GetSource_FromThis(), at, v, shard, extra ? dmgFull : dmg, rush ? 0.1f : 0.15f, Projectile.owner, rush ? 1f : 0f);
		}
		if (sharpTicks > 0)
			Projectile.NewProjectile(Projectile.GetSource_FromThis(), from, baseDir * 14f, ModContent.ProjectileType<SharpEmeraldProjectile>(), BigEmeraldDamage(owner, lvl), 1f, Projectile.owner, target.whoAmI);
	}

	Vector2 HandPos(NPC target)
	{
		float up = target != null ? MathHelper.Clamp((target.Center.Y - Projectile.Center.Y) / 120f, -1f, 1f) : 0f;
		return Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 16f, -4f + up * 10f);
	}

	void EmeraldBurst(Vector2 at, int n, float speed)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < n; i++)
		{
			Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(speed * 0.4f, speed);
			Dust d = Dust.NewDustPerfect(at, i % 3 == 0 ? DustID.GemEmerald : DustID.FireworksRGB, v, 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.4f)), Main.rand.NextFloat(0.9f, 1.4f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		Lighting.AddLight(at, Kit.AuraColor.ToVector3() * 1.2f);
	}

	void EmeraldSwirl(float strength)
	{
		if (Main.dedServ) return;
		int n = 1 + (int)(strength * 2f);
		for (int i = 0; i < n; i++)
		{
			Vector2 dir = Main.rand.NextVector2Unit();
			float r = Main.rand.NextFloat(50f, 90f);
			Dust d = Dust.NewDustPerfect(Projectile.Center + dir * r, DustID.FireworksRGB, -dir * Main.rand.NextFloat(3f, 5f), 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.3f)), 0.9f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}
}
