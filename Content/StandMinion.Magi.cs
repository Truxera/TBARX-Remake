using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion
{
	enum MrPhase { Off, FlameInto, CrossInto, CrossHold, CrossTrans, CrossLoop }
	MrPhase mr;
	int mrShots, mrTimer, flameTicks, flameTotal, breathTimer;
	bool mrFalcon, mrFired, mrAlt, mrInCombat, mrBoomed;
	NPC mrTarget, crossTarget;
	Vector2 crossPos;
	SlotId crossSlot = SlotId.Invalid;
	const int CrossTransTicks = 26;
	const int CrossLoopTicks = 96;

	float MrRange(int lvl) => StandLevels.RangeTiles(lvl, Kit.MaxRangeTiles, Kit.MinRangeTiles) * 16f;
	float CrossReach(int lvl) => Math.Min(MrRange(lvl) * 1.5f, StandLevels.SkillReachMaxTiles * 16f);
	bool InCrossReach(Player owner, NPC n, int lvl) => Vector2.Distance(owner.Center, n.Center) <= CrossReach(lvl) + n.width * 0.5f;

	public static float FireballBase(StandKit kit, int lvl) => StandLevels.Dps(lvl) * kit.DamageMult * StandLevels.MagiThrowTicks / 60f;
	public static float BreathBase(int lvl) => StandLevels.Dps(lvl) * StandLevels.MagiBreathDps * StandLevels.MagiBreathPeriod / 60f;

	int MagicDmg(Player owner, float baseDmg) => Math.Max(1, (int)Math.Round(StandDamage.Total(owner, DamageClass.Magic).ApplyTo(baseDmg)));
	public int FireballDamage(Player owner, int lvl) => MagicDmg(owner, FireballBase(Kit, lvl) * Kit.AutoMult);

	bool MrBusy => mr != MrPhase.Off;
	public bool FlameFlight => Kit.Magi && flameTicks > 0;
	bool MrCharging => mr == MrPhase.CrossInto || mr == MrPhase.CrossHold;

	bool MrSkill1(StandPlayer sp, bool remote)
	{
		if (!remote && (sp.TpCooldown > 0 || flameTicks > 0)) { sp.Deny(1); return false; }
		if (MrBusy || sp.FrozenInTime) return false;
		mr = MrPhase.FlameInto; mrBoomed = false; mrFalcon = false;
		anim.Play(Kit.FlameInto);
		Play(Kit.SndFlameInto, Kit.VolFlameInto);
		return true;
	}

	bool MrSkill2(StandPlayer sp, bool remote)
	{
		if (!remote && sp.TsCooldown > 0) { sp.Deny(2); return false; }
		if (MrBusy || sp.FrozenInTime) return false;
		Player owner = Main.player[Projectile.owner];
		mr = MrPhase.CrossInto; mrTimer = 0; mrFalcon = false;
		crossTarget = remote ? null : FindCutTarget(owner, sp.Level, 260f, CrossReach(sp.Level));
		crossPos = crossTarget?.Center ?? owner.Center;
		anim.Play(Kit.CrossInto);
		if (!Main.dedServ && Kit.SndCrossInto != null)
			crossSlot = StandSounds.Play(new SoundStyle(Kit.SndCrossInto) { Volume = Kit.VolCrossInto }, Projectile.Center);
		return true;
	}

	void MrRetarget(Player owner, int lvl)
	{
		if (Projectile.owner != Main.myPlayer) return;
		NPC n = FindCutTarget(owner, lvl, 200f, CrossReach(lvl));
		if (n == null) { if (crossTarget != null && !Valid(crossTarget)) crossTarget = null; return; }
		if (crossTarget == null || !Valid(crossTarget) || n == crossTarget) { crossTarget = n; return; }
		if (Vector2.Distance(Main.MouseWorld, n.Center) < Vector2.Distance(Main.MouseWorld, crossTarget.Center) - 12f) crossTarget = n;
	}

	void MrSkillState(Player owner, StandPlayer sp, int lvl)
	{
		bool mine = Projectile.owner == Main.myPlayer;
		switch (mr)
		{
			case MrPhase.FlameInto:
			{
				facingRight = owner.direction > 0;
				MoveSoft(owner.Center + new Vector2(owner.direction * 34f, -12f), 0.2f);
				PlayOnce(Kit.FlameInto);
				if (!mrBoomed)
				{
					FireSwirl(0.3f + 0.7f * anim.Frame / Math.Max(1f, Kit.FlameBoomFrame));
					if (anim.Frame >= Kit.FlameBoomFrame)
					{
						mrBoomed = true;
						Play(Kit.SndFlameActive, Kit.VolFlameActive);
						flameTicks = flameTotal = StandLevels.Ticks(StandLevels.MagiFlameSeconds(lvl));
						MagiFx.Explosion(Projectile.Center, 110f, 1.6f);
						FireRing(Projectile.Center, 40, 9f);
						if (!Main.dedServ)
							Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(Projectile.Center, Main.rand.NextVector2Unit(), 5f, 10f, 16, 1600f, "TBARX_MRFlame"));
					}
				}
				if (mrBoomed && anim.Frame >= Kit.FlameBoomFrame + 1 && anim.Frame <= Kit.FlameBoomFrame + 4 && mine)
				{
					float lift = MathHelper.Lerp(4.5f, 9.5f, StandLevels.Frac(lvl));
					if (owner.velocity.Y > -lift) owner.velocity.Y = -lift;
					owner.fallStart = (int)(owner.position.Y / 16f);
				}
				if (anim.Finished) { mr = MrPhase.Off; anim.Play(Kit.FlameLoop); }
				break;
			}
			case MrPhase.CrossInto:
			case MrPhase.CrossHold:
			{
				bool held = mine && sp.Skill2Held;
				if (crossTarget != null && (!Valid(crossTarget) || mine && !InCrossReach(owner, crossTarget, lvl))) crossTarget = null;
				if (held || crossTarget == null) MrRetarget(owner, lvl);
				if (crossTarget != null) crossPos = crossTarget.Center;
				facingRight = crossTarget != null ? crossPos.X > owner.Center.X : owner.direction > 0;
				MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 36f, -12f), 0.2f);
				mrTimer++;
				if (mr == MrPhase.CrossInto)
				{
					PlayOnce(Kit.CrossInto);
					if (anim.Frame >= Kit.CrossHoldFrame) { mr = MrPhase.CrossHold; anim.Play(Kit.CrossHold, false, Kit.CrossTransFrame); }
				}
				else PlayIf(Kit.CrossHold, false, Kit.CrossTransFrame);
				float p = Math.Min(1f, mrTimer / (float)StandLevels.MagiCrossChargeTicks);
				CrossChargeFx(owner, p);
				if (mrTimer == StandLevels.MagiCrossChargeTicks) ChargeReadyBurst();
				if (mrTimer >= StandLevels.MagiCrossChargeTicks && mine && !held)
				{
					if (crossTarget == null) { MrCancelCross(); Net.SendMagiCross(Projectile.owner, false, Vector2.Zero); }
					else
					{
						StartCrossTrans();
						sp.SetTsCooldown(StandLevels.MagiCrossCooldown(lvl));
						Net.SendMagiCross(Projectile.owner, true, crossPos);
					}
				}
				break;
			}
			case MrPhase.CrossTrans:
			{
				facingRight = crossPos.X > owner.Center.X;
				MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 36f, -12f), 0.2f);
				if (crossTarget != null && Valid(crossTarget)) crossPos = crossTarget.Center;
				anim.Hold(Kit.CrossInto, Kit.CrossTransFrame);
				FireSwirl(1f);
				if (++mrTimer >= CrossTransTicks)
				{
					mr = MrPhase.CrossLoop; mrTimer = 0;
					anim.Play(Kit.CrossLoop);
					if (mine)
					{
						Vector2 at = CrossBase(lvl);
						int dmg = MagicDmg(owner, FireballBase(Kit, lvl) * StandLevels.MagiCrossMult);
						Projectile.NewProjectile(Projectile.GetSource_FromThis(), at, Vector2.Zero, ModContent.ProjectileType<MagiCross>(), dmg, 10f, Projectile.owner);
					}
					FireRing(Projectile.Center, 30, 7f);
				}
				break;
			}
			case MrPhase.CrossLoop:
				facingRight = crossPos.X > owner.Center.X;
				MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 36f, -12f), 0.2f);
				PlayIf(Kit.CrossLoop);
				if (Main.rand.NextBool(2)) FireSwirl(0.5f);
				if (++mrTimer >= CrossLoopTicks) { mr = MrPhase.Off; anim.Play(Kit.Idle); }
				break;
		}
	}

	Vector2 CrossBase(int lvl)
	{
		float bottom = crossTarget != null && Valid(crossTarget) ? crossTarget.Bottom.Y : crossPos.Y + 20f;
		float maxDepth = 83f * StandLevels.MagiCrossScale(lvl) * 0.55f;
		int tx = (int)(crossPos.X / 16f);
		for (float y = bottom - 8f; y < bottom + maxDepth; y += 8f)
		{
			int ty = (int)(y / 16f);
			if (WorldGen.InWorld(tx, ty) && WorldGen.SolidTile(tx, ty) && !WorldGen.SolidTile(tx, ty - 1)) return new Vector2(crossPos.X, ty * 16f);
		}
		return new Vector2(crossPos.X, bottom + 12f);
	}

	void StartCrossTrans()
	{
		mr = MrPhase.CrossTrans; mrTimer = 0;
		anim.Hold(Kit.CrossInto, Kit.CrossTransFrame);
		StandSounds.FadeOut(crossSlot, 0.25f); crossSlot = SlotId.Invalid;
		Play(Kit.SndCrossFlare, Kit.VolCrossFlare);
		MagiFx.Explosion(Projectile.Center, 70f, 1f);
	}

	void MrCancelCross()
	{
		StandSounds.FadeOut(crossSlot, 0.2f); crossSlot = SlotId.Invalid;
		mr = MrPhase.Off; anim.Play(Kit.Idle);
	}

	public void RemoteMagiCross(bool go, Vector2 pos)
	{
		if (Projectile.owner == Main.myPlayer || !Kit.Magi) return;
		if (!go) { if (MrCharging) MrCancelCross(); return; }
		crossTarget = null; crossPos = pos;
		StartCrossTrans();
	}

	void MrTick(Player owner, StandPlayer sp, int lvl)
	{
		if (flameTicks <= 0) return;
		if (--flameTicks == 0) { sp.SetTpCooldown(StandLevels.SharpCooldown(lvl)); return; }
		if (Net.MP && Projectile.owner == Main.myPlayer) NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, owner.whoAmI);
		if (Main.dedServ) return;
		for (int i = 0; i < 2; i++)
		{
			Vector2 at = Projectile.Center + new Vector2(Main.rand.NextFloat(-22f, 22f), Main.rand.NextFloat(-30f, 34f));
			MagiFx.D(at, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.5f, 0.5f), -Main.rand.NextFloat(1.5f, 3.5f)), default, Main.rand.NextFloat(1.3f, 2.1f)).fadeIn = 0.4f;
		}
		if (Main.rand.NextBool(4))
			MagiFx.D(Projectile.Center + Main.rand.NextVector2Circular(30f, 40f), DustID.FireworksRGB, new Vector2(0f, -Main.rand.NextFloat(1f, 2.5f)), MagiFx.Heat(Main.rand.NextFloat(0.5f)), 0.7f);
		Lighting.AddLight(Projectile.Center, 0.9f, 0.45f, 0.1f);
		if (owner.velocity.Y != 0f)
		{
			for (int i = 0; i < 2; i++)
				MagiFx.D(owner.Bottom + new Vector2(Main.rand.NextFloat(-8f, 8f), -4f), DustID.Torch, new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(1.5f, 3.5f)) + owner.velocity * -0.15f, default, Main.rand.NextFloat(1.4f, 2.2f)).fadeIn = 0.4f;
			if (Main.rand.NextBool(3))
				MagiFx.D(owner.Center + new Vector2(-owner.direction * 10f, -6f), DustID.FireworksRGB, new Vector2(-owner.direction * Main.rand.NextFloat(1f, 2f), Main.rand.NextFloat(-1f, 1f)), MagiFx.Heat(Main.rand.NextFloat(0.5f)), 0.7f);
			Lighting.AddLight(owner.Bottom, 0.7f, 0.35f, 0.08f);
		}
	}

	void MrForceEnd(StandPlayer sp)
	{
		if (flameTicks > 0) { flameTicks = 0; sp.SetTpCooldown(StandLevels.SharpCooldown(sp.Level)); }
		StandSounds.FadeOut(crossSlot, 0.15f); crossSlot = SlotId.Invalid;
		mr = MrPhase.Off; mrFalcon = false;
	}

	bool IsThrowSheet(Sheet s) => s != null && (s == Kit.Throw1 || s == Kit.Throw2);

	void MagiCombatOrIdle(Player owner, StandPlayer sp, int lvl)
	{
		MoveSoft(IdleSpot(owner) + new Vector2(0f, -6f), 0.14f);
		NPC t = FindTarget(owner, MrRange(lvl));
		if (t != null) { curTarget = mrTarget = t; }
		NPC aim = t ?? (mrTarget != null && mrTarget.active ? mrTarget : null);
		if (aim != null && Math.Abs(aim.Center.X - Projectile.Center.X) > 4f) facingRight = aim.Center.X > Projectile.Center.X;

		if (flameTicks > 0 && !mrFalcon)
		{
			mrInCombat = false;
			if (t == null) { PlayIf(Kit.Idle); facingRight = owner.direction > 0; return; }
			PlayIf(Kit.FlameLoop);
			Breathe(owner, lvl, t);
			return;
		}

		if (t == null && !mrFalcon)
		{
			if (mrInCombat && (anim.Finished || !IsThrowSheet(anim.Sheet)))
			{
				mrInCombat = false; mrShots = 0; curTarget = null;
				anim.Play(Kit.Idle);
			}
			if (!mrInCombat) { facingRight = owner.direction > 0; PlayIf(Kit.Idle); return; }
		}
		else if (!mrInCombat) { mrInCombat = true; mrShots = 0; anim.Play(Kit.Idle); }

		if (!mrFalcon)
		{
			if (!IsThrowSheet(anim.Sheet) || anim.Finished)
			{
				if (mrShots >= 6 && t != null) { mrFalcon = true; mrFired = false; anim.Play(Kit.FalconCharge); return; }
				if (t == null) return;
				anim.Play(mrAlt ? Kit.Throw2 : Kit.Throw1);
				mrAlt = !mrAlt; mrFired = false;
			}
			if (!mrFired && anim.Frame >= anim.Sheet.HitFrame)
			{
				mrFired = true; mrShots++;
				ThrowFireball(owner, lvl);
			}
		}
		else
		{
			PlayOnce(Kit.FalconCharge);
			if (!mrFired)
			{
				float p = anim.Frame / (float)Math.Max(1, Kit.FalconFireFrame);
				if (anim.Frame >= 3) FalconChargeFx(p);
				if (anim.Frame >= Kit.FalconFireFrame) { mrFired = true; LaunchFalcon(owner, lvl, aim); }
			}
			if (anim.Finished) { mrFalcon = false; mrShots = 0; anim.Play(Kit.Idle); }
		}
	}

	Vector2 HandPoint => Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 44f, -10f);
	Vector2 MouthPoint => Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 26f, -36f);

	void ThrowFireball(Player owner, int lvl)
	{
		Vector2 at = HandPoint;
		if (!Main.dedServ)
		{
			MagiBooms.Add(at, 22f, 0.5f);
			for (int i = 0; i < 6; i++) MagiFx.D(at, DustID.Torch, new Vector2((facingRight ? 1f : -1f) * Main.rand.NextFloat(1f, 3f), Main.rand.NextFloat(-2f, 0.5f)), default, 1.6f);
			SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.3f, Pitch = -0.1f, MaxInstances = 4 }, at);
		}
		if (Projectile.owner != Main.myPlayer) return;
		Vector2 v = new((facingRight ? 1f : -1f) * 7f, -1f);
		Projectile.NewProjectile(Projectile.GetSource_FromThis(), at, v, ModContent.ProjectileType<MagiFireball>(), FireballDamage(owner, lvl), 0.8f, Projectile.owner, 0f);
	}

	void LaunchFalcon(Player owner, int lvl, NPC aim)
	{
		Vector2 at = Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 50f, -12f);
		MagiFx.Explosion(at, 50f, 0.8f);
		if (!Main.dedServ) SoundEngine.PlaySound(SoundID.DD2_BetsyFireballShot with { Volume = 0.6f, Pitch = 0.2f }, at);
		if (Projectile.owner != Main.myPlayer) return;
		int dmg = MagicDmg(owner, FireballBase(Kit, lvl) * Kit.AutoMult * StandLevels.MagiFalconMult);
		Projectile.NewProjectile(Projectile.GetSource_FromThis(), at, new Vector2((facingRight ? 1f : -1f) * 6f, -1f), ModContent.ProjectileType<MagiFalcon>(), dmg, 3f, Projectile.owner, aim?.whoAmI ?? -1);
	}

	void Breathe(Player owner, int lvl, NPC t)
	{
		Vector2 from = MouthPoint;
		Vector2 dir = (t.Center + t.velocity * 6f - from).SafeNormalize(new Vector2(facingRight ? 1f : -1f, 0f));
		if (!Main.dedServ)
		{
			for (int i = 0; i < 3; i++)
			{
				Vector2 v = dir.RotatedByRandom(0.28f) * Main.rand.NextFloat(5f, 11f);
				MagiFx.D(from + Main.rand.NextVector2Circular(3f, 3f), DustID.Torch, v, default, Main.rand.NextFloat(1.8f, 2.8f)).fadeIn = 0.8f;
			}
			if (Main.rand.NextBool(2)) MagiFx.D(from, DustID.FireworksRGB, dir.RotatedByRandom(0.35f) * Main.rand.NextFloat(4f, 8f), MagiFx.Heat(Main.rand.NextFloat(0.3f)), 0.8f);
			Lighting.AddLight(from + dir * 40f, 1f, 0.5f, 0.12f);
			if (tickCount % 12 == 0) SoundEngine.PlaySound(SoundID.Item34 with { Volume = 0.35f, MaxInstances = 3 }, from);
		}
		if (++breathTimer < StandLevels.MagiBreathPeriod) return;
		breathTimer = 0;
		if (Projectile.owner != Main.myPlayer) return;
		int dmg = MagicDmg(owner, BreathBase(lvl));
		int count = StandLevels.MagiBreathCount(lvl);
		for (int k = 0; k < count; k++)
		{
			float speed = Main.rand.NextFloat(11.5f, 15f);
			Vector2 vel = dir.RotatedBy(Main.rand.NextFloat(-0.2f, 0.2f)) * speed;
			float life = (MrRange(lvl) + 80f) / speed;
			Projectile.NewProjectile(Projectile.GetSource_FromThis(), from + Main.rand.NextVector2Circular(4f, 4f), vel, ModContent.ProjectileType<MagiFireball>(), dmg, 0.5f, Projectile.owner, 1f, 0f, life);
		}
	}

	void FireRing(Vector2 at, int n, float speed)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < n; i++)
		{
			Vector2 v = (i / (float)n * MathHelper.TwoPi).ToRotationVector2() * speed * Main.rand.NextFloat(0.85f, 1.05f);
			MagiFx.D(at, i % 2 == 0 ? DustID.Torch : DustID.FireworksRGB, v, MagiFx.Heat(Main.rand.NextFloat(0.4f)), i % 2 == 0 ? 2.2f : 1.1f);
		}
	}

	void FireSwirl(float strength)
	{
		if (Main.dedServ) return;
		int n = 1 + (int)(strength * 2.5f);
		for (int i = 0; i < n; i++)
		{
			Vector2 dir = Main.rand.NextVector2Unit();
			float r = Main.rand.NextFloat(50f, 100f);
			MagiFx.D(Projectile.Center + dir * r, i % 2 == 0 ? DustID.Torch : DustID.FireworksRGB, -dir * Main.rand.NextFloat(3f, 6f), MagiFx.Heat(Main.rand.NextFloat(0.4f)), i % 2 == 0 ? 1.8f : 0.9f);
		}
	}

	void FalconChargeFx(float p)
	{
		if (Main.dedServ) return;
		Vector2 hand = Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 20f, -4f);
		int n = 1 + (int)(p * 2f);
		for (int i = 0; i < n; i++)
		{
			Vector2 dir = Main.rand.NextVector2Unit();
			MagiFx.D(hand + dir * MathHelper.Lerp(60f, 30f, p), DustID.Torch, -dir * MathHelper.Lerp(2.5f, 5f, p), default, 1.5f);
		}
		Lighting.AddLight(hand, new Vector3(0.8f, 0.4f, 0.1f) * p);
	}

	void CrossChargeFx(Player owner, float p)
	{
		if (Main.dedServ) return;
		FireSwirl(0.4f + p);
		int n = (int)(1 + p * 4f);
		for (int i = 0; i < n; i++)
		{
			Vector2 at = owner.Center + new Vector2(Main.rand.NextFloat(-1f, 1f) * 700f, Main.rand.NextFloat(-1f, 1f) * 420f);
			if (Collision.SolidCollision(at, 2, 2)) continue;
			if (Main.rand.NextBool(3)) MagiFx.D(at, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.5f, 0.5f), -Main.rand.NextFloat(1.5f, 3f)), default, Main.rand.NextFloat(1.2f, 2f));
			else MagiFx.D(at, DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -Main.rand.NextFloat(1f, 3f)), MagiFx.Heat(Main.rand.NextFloat()), Main.rand.NextFloat(0.5f, 0.9f));
		}
		if (crossTarget != null && Valid(crossTarget) && Main.rand.NextFloat() < 0.3f + p)
		{
			Vector2 at = new(crossTarget.Center.X + Main.rand.NextFloat(-1f, 1f) * crossTarget.width, crossTarget.Bottom.Y);
			MagiFx.D(at, DustID.Torch, new Vector2(0f, -Main.rand.NextFloat(2f, 5f) * (0.5f + p)), default, 1.6f + p);
		}
		Lighting.AddLight(Projectile.Center, new Vector3(1f, 0.5f, 0.12f) * (0.4f + p));
	}

	void DrawMagiMarker()
	{
		if (Projectile.owner != Main.myPlayer || !MrCharging || crossTarget == null || !Valid(crossTarget)) return;
		float p = Math.Min(1f, mrTimer / (float)StandLevels.MagiCrossChargeTicks);
		Vector2 c = crossTarget.Center - Main.screenPosition;
		float time = Main.GlobalTimeWrappedHourly;
		float r = (Math.Max(crossTarget.width, crossTarget.height) * 0.5f + 22f) * (1f + 0.06f * (float)Math.Sin(time * 9f));
		Texture2D soft = MagiFx.Soft, ring = MagiFx.Ring;
		Color rc = MagiFx.Heat(1f - p) * (0.5f + 0.4f * p); rc.A = 0;
		Main.EntitySpriteDraw(ring, c, null, rc, 0f, ring.Size() / 2f, r * 2f / ring.Width, SpriteEffects.None, 0);
		for (int k = 0; k < 8; k++)
		{
			float a = time * 2.2f + k * MathHelper.TwoPi / 8f;
			Color fc = MagiFx.Hot * 0.8f; fc.A = 0;
			Main.EntitySpriteDraw(soft, c + a.ToRotationVector2() * r, null, fc, 0f, soft.Size() / 2f, (10f + 6f * p) / soft.Width, SpriteEffects.None, 0);
		}
		Texture2D cross = Tex(Kit.FistFront.Replace("MRFireball", "MRCrossFire"));
		if (cross != null)
		{
			int fh = cross.Height / 8;
			Rectangle src = new(0, ((int)(time * 12f) % 8) * fh, cross.Width, fh);
			Color cc = Color.Lerp(new Color(255, 80, 20), Color.White, p * 0.4f) * (0.15f + 0.45f * p); cc.A = 0;
			Main.EntitySpriteDraw(cross, c + new Vector2(0f, -10f), src, cc, 0f, new Vector2(cross.Width / 2f, fh / 2f), 1.2f + 0.4f * p, SpriteEffects.None, 0);
		}
	}
}
