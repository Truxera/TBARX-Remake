using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion
{
	enum WPhase : byte { None, Get, Hold, Attack }
	WPhase wp;
	int wStep, wT, wLastFrame = -1;
	bool wHit, wBroke;
	float clockA;
	Vector2 clockPos;
	float clockSpin;

	float WeaponChargeP
	{
		get
		{
			if (wp != WPhase.Attack || Kit.Finisher == null || wStep >= Kit.Finisher.Length) return -1f;
			var st = Kit.Finisher[wStep];
			if (st.ChargeFrom < 0 || anim.Frame < st.ChargeFrom || anim.Frame >= st.HitFrame) return -1f;
			float a = st.Sheet.Ticks(st.ChargeFrom), b = st.Sheet.Ticks(st.HitFrame);
			return MathHelper.Clamp((wT - a) / Math.Max(1f, b - a), 0f, 1f);
		}
	}

	void StartWeaponGet()
	{
		wp = WPhase.Get; wT = 0; wLastFrame = -1; wStep = 0;
		finStep = -1; rushTicks = 0; atkCat = 0;
		fists.Clear();
		anim.Play(Kit.WeaponGet);
	}

	void WeaponState(Player owner, NPC t)
	{
		if (t != null) curTarget = t;
		else curTarget = null;
		if (t != null)
		{
			float dx = owner.Center.X - t.Center.X;
			if (!inCombat) combatSide = dx >= 0f ? 1 : -1;
			else if (Math.Abs(dx) > 24f) combatSide = dx > 0f ? 1 : -1;
		}
		switch (wp)
		{
			case WPhase.Get:
				if (!anim.Is(Kit.WeaponGet)) { anim.Play(Kit.WeaponGet); wT = 0; wLastFrame = -1; }
				wT++;
				if (t != null) { inCombat = true; MoveFast(WeaponAnchor(t, 0)); FaceTarget(t); }
				else { inCombat = false; facingRight = owner.direction > 0; MoveSoft(IdleSpot(owner), 0.14f); }
				if (anim.Frame != wLastFrame)
				{
					wLastFrame = anim.Frame;
					if (anim.Frame == Kit.WeaponGetSnd1) { Play(Kit.SndSpawn, Kit.VolSpawn); WorldFlashFx(false); }
					if (anim.Frame == Kit.WeaponGetSnd2) { Play(Kit.SndSpawn, Kit.VolSpawn); WorldFlashFx(true); }
				}
				if (anim.Finished) { wp = WPhase.Hold; anim.Play(Kit.WeaponIdle); }
				break;

			case WPhase.Hold:
				if (t != null && Mine) { BeginWeaponAttack(t); goto case WPhase.Attack; }
				inCombat = false; finStep = -1;
				facingRight = owner.direction > 0;
				MoveSoft(IdleSpot(owner) + new Vector2(-owner.direction * 6f, 0f), 0.14f);
				PlayIf(Kit.WeaponIdle);
				if (!Main.dedServ && tickCount % 24 == 0)
				{
					Dust d = Dust.NewDustPerfect(SpritePoint(63f, 54f) + Main.rand.NextVector2Circular(6f, 6f), DustID.FireworksRGB, new Vector2(0f, -0.6f), 0, Color.Lerp(Kit.AuraColor, Color.White, 0.5f), 0.7f); TimeStopWorldFx.Mark(d);
					d.noGravity = true;
				}
				break;

			case WPhase.Attack:
				WeaponAttackTick(owner, t);
				break;
		}
	}

	void BeginWeaponAttack(NPC t)
	{
		wp = WPhase.Attack; wT = 0; wHit = false; wBroke = false; wLastFrame = -1;
		inCombat = true; finStep = wStep;
		var st = Kit.Finisher[wStep];
		anim.Play(st.Sheet, false, st.Limit);
		if (t == null) return;
		Vector2 anchor = WeaponAnchor(t, wStep);
		if (Vector2.Distance(Projectile.Center, anchor) > 600f) Projectile.Center = anchor;
	}

	void WeaponAttackTick(Player owner, NPC t)
	{
		var st = Kit.Finisher[wStep];
		finStep = wStep;
		if (!anim.Is(st.Sheet, false, st.Limit)) { anim.Play(st.Sheet, false, st.Limit); wT = 0; wHit = false; wLastFrame = -1; }
		if (t == null && !wHit && Mine) { wp = WPhase.Hold; finStep = -1; inCombat = false; anim.Play(Kit.WeaponIdle); return; }
		NPC tgt = t ?? curTarget;
		if (tgt != null && tgt.active) { MoveFast(WeaponAnchor(tgt, wStep)); FaceTarget(tgt); }
		wT++;
		int hitTick = Math.Max(1, st.Sheet.Ticks(st.HitFrame));
		bool frameChanged = anim.Frame != wLastFrame;
		wLastFrame = anim.Frame;
		float cp = WeaponChargeP;
		if (cp >= 0f)
		{
			WorldChargeFx(cp);
			if (frameChanged) ClockTick(anim.Frame - st.ChargeFrom);
		}
		if (wT == hitTick - 3) Swing(st.Heavy);
		if (wT == hitTick)
		{
			wHit = true; hitActive = 3;
			if (st.Heavy) WorldHeavyFx(); else WorldStrongFx();
		}
		if (st.BreakFrame >= 0 && !wBroke && anim.Frame >= st.BreakFrame) { wBroke = true; SignBreakFx(); }
		if (wT >= st.Ticks)
		{
			wStep++; wT = 0; finStep = -1;
			if (wStep >= Kit.Finisher.Length)
			{
				wp = WPhase.None; wStep = 0; cycle.Reset(); rushTicks = 0; netIgnore = 30;
				anim.Play(Kit.Idle);
				if (t == null) inCombat = false;
			}
			else if (t != null && Mine) BeginWeaponAttack(t);
			else { wp = WPhase.Hold; inCombat = false; anim.Play(Kit.WeaponIdle); }
		}
	}

	void FaceTarget(NPC t)
	{
		if (Math.Abs(t.Center.X - Projectile.Center.X) > 6f) facingRight = t.Center.X > Projectile.Center.X;
	}

	Vector2 WeaponAnchor(NPC t, int step)
	{
		float gap = Kit.Finisher != null && step < Kit.Finisher.Length && Kit.Finisher[step].Gap >= 0f ? Kit.Finisher[step].Gap : Kit.CombatGap;
		return t.Center + new Vector2(combatSide * (t.width * 0.5f + gap), -4f);
	}

	Vector2 SpritePoint(float sx, float sy) => Projectile.Center + new Vector2((facingRight ? -1f : 1f) * sx, sy);

	Vector2 Front => new(facingRight ? 1f : -1f, 0f);

	bool Mine => Projectile.owner == Main.myPlayer;

	int netIgnore;
	WPhase sentWp; int sentStep = -9, sentFin = -9, sentDash = -9; bool sentBack;

	void FinisherNetCheck()
	{
		if (netIgnore > 0) netIgnore--;
		if (!Mine || !Net.MP || Kit.Finisher == null) return;
		if (wp != sentWp || wStep != sentStep || finStep != sentFin || finDash != sentDash || finBack != sentBack) { sentWp = wp; sentStep = wStep; sentFin = finStep; sentDash = finDash; sentBack = finBack; Projectile.netUpdate = true; }
	}

	void ReceiveWeapon(WPhase rwp, int rstep)
	{
		if (Mine || !Kit.WeaponFinisher || Kit.Finisher == null || !init || !spawnDone || despawning) return;
		rstep = Math.Clamp(rstep, 0, Kit.Finisher.Length - 1);
		switch (rwp)
		{
			case WPhase.Get:
				if (wp == WPhase.None && netIgnore == 0) { inCombat = true; StartWeaponGet(); }
				break;
			case WPhase.Hold:
				if (wp == WPhase.None && netIgnore == 0) { wp = WPhase.Hold; anim.Play(Kit.WeaponIdle); }
				else if (wp == WPhase.Attack && !wHit) { wp = WPhase.Hold; finStep = -1; inCombat = false; anim.Play(Kit.WeaponIdle); }
				if (wp == WPhase.Hold) wStep = rstep;
				break;
			case WPhase.Attack:
				if (wp == WPhase.Get) break;
				if (wp == WPhase.Attack && wStep == rstep) break;
				if (wp == WPhase.None && netIgnore > 0) break;
				if (wp == WPhase.Hold && rstep < wStep) break;
				wp = WPhase.Hold; wStep = rstep;
				BeginWeaponAttack(curTarget);
				break;
			case WPhase.None:
				if (wp == WPhase.Hold) { wp = WPhase.None; wStep = 0; anim.Play(Kit.Idle); }
				break;
		}
	}

	void ReceiveFinisher(int r)
	{
		if (Mine || Kit.WeaponFinisher || Kit.Finisher == null || !init || !spawnDone || despawning) return;
		if (r >= 0 && r < Kit.Finisher.Length && finStep < 0 && netIgnore == 0)
		{
			inCombat = true; StartFinisher();
			if (r > 0) { finStep = r; anim.Play(Kit.Finisher[r].Sheet, false, Kit.Finisher[r].Limit); }
		}
		else if (r < 0 && finStep >= 0) { EndCombat(); netIgnore = 30; }
	}

	void WorldFlashFx(bool appear)
	{
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		Vector2 c = Projectile.Center;
		for (int i = 0; i < 24; i++)
		{
			Vector2 v = (i / 24f * MathHelper.TwoPi).ToRotationVector2() * (appear ? 5.5f : 3f) * (frozen ? 0.15f : 1f);
			Dust d = Dust.NewDustPerfect(c, DustID.FireworksRGB, appear ? v : -v * 0.2f, 0, i % 3 == 0 ? Color.White : FinColor, appear ? 1.1f : 0.9f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
			if (!appear) d.position = c - v * 9f;
		}
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(c + Main.rand.NextVector2Circular(16f, 26f), DustID.GoldFlame, Main.rand.NextVector2Circular(2f, 2f), 0, default, 1.4f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		AddGhost(c, appear ? 0.6f : 0.4f);
		if (appear) for (int i = 0; i < 4; i++) streaks.Add(new Streak { X = Main.rand.NextFloat(-20f, 20f), Y = Main.rand.NextFloat(-24f, 24f), Len = Main.rand.NextFloat(40f, 80f), Life = 8, MaxLife = 8 });
	}

	void WorldChargeFx(float p)
	{
		if (Main.dedServ) return;
		Vector2 ball = SignBall();
		clockPos = ball;
		for (int i = 0; i < 1 + (int)(p * 2f); i++)
		{
			if (!Main.rand.NextBool(2)) continue;
			Vector2 from = ball + Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(50f, 90f);
			Dust d = Dust.NewDustPerfect(from, DustID.FireworksRGB, (ball - from) * (0.06f + 0.08f * p), 0, i % 2 == 0 ? FinColor : Color.White, 0.6f + 0.6f * p); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (tickCount % 4 == 0) AddGhost(Projectile.Center + Main.rand.NextVector2Circular(3f, 3f), 0.2f + 0.3f * p);
	}

	Vector2 SignBall()
	{
		var st = Kit.Finisher[wStep];
		float off = st.Sheet.OffX, offY = st.Sheet.OffY;
		int k = Math.Clamp(anim.Frame - Math.Max(0, st.ChargeFrom), 0, 2);
		float cx = k == 0 ? 72f : k == 1 ? 76f : 80f;
		return SpritePoint(off + cx, offY - 12f);
	}

	void ClockTick(int k)
	{
		if (Main.dedServ) return;
		Vector2 ball = SignBall();
		for (int i = 0; i < 10; i++)
		{
			Dust d = Dust.NewDustPerfect(ball, DustID.FireworksRGB, (i / 10f * MathHelper.TwoPi).ToRotationVector2() * (2f + k), 0, FinColor, 0.8f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void Swing(bool heavy)
	{
		if (Main.dedServ) return;
		float v = (heavy ? 0.45f : 0.32f) * StandSounds.Regional(Projectile.Center);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item1 with { Volume = v, Pitch = heavy ? -0.7f : -0.45f, PitchVariance = 0.08f, MaxInstances = 3 }, Projectile.Center);
	}

	void Clang(float pitch, float vol)
	{
		if (Main.dedServ) return;
		float v = vol * StandSounds.Regional(Projectile.Center);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.NPCHit4 with { Volume = v, Pitch = pitch, PitchVariance = 0.06f, MaxInstances = 3 }, Projectile.Center);
	}

	Vector2 SignImpact()
	{
		float[] b = Kit.Finisher[Math.Clamp(wStep, 0, Kit.Finisher.Length - 1)].Box ?? new[] { 20f, 110f, -30f, 30f };
		float fx = facingRight ? 1f : -1f;
		float minX = Math.Max(b[0], 20f), maxX = b[1] - 10f;
		Vector2 local = new((minX + maxX) * 0.5f, (b[2] + b[3]) * 0.5f);
		if (curTarget != null && Valid(curTarget))
		{
			Vector2 rel = curTarget.Center - Projectile.Center;
			local = new(MathHelper.Clamp(rel.X * fx, minX, maxX), MathHelper.Clamp(rel.Y, b[2] + 8f, b[3] - 8f));
		}
		return Projectile.Center + new Vector2(local.X * fx, local.Y);
	}

	void WorldStrongFx()
	{
		float ip = -0.05f;
		Impact(ip - 0.32f, 0.32f);
		Clang(-0.25f, 0.3f);
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 f = Front;
		Vector2 imp = SignImpact();
		for (int i = 0; i < 10; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.Torch, (f.RotatedByRandom(1.1f) * Main.rand.NextFloat(3f, 7f) + new Vector2(0f, -2f)) * sp, 0, default, Main.rand.NextFloat(0.9f, 1.3f)); TimeStopWorldFx.Mark(d);
			d.noGravity = frozen;
		}
		for (int i = 0; i < 4; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.Iron, f.RotatedByRandom(0.9f) * Main.rand.NextFloat(2f, 5f) * sp, 0, default, 1f); TimeStopWorldFx.Mark(d);
		}
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.GoldFlame, f.RotatedByRandom(0.8f) * Main.rand.NextFloat(3f, 9f) * sp, 0, default, 1.6f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 4; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(20f, 60f), Y = Main.rand.NextFloat(-30f, 30f), Len = Main.rand.NextFloat(70f, 120f), Life = 8, MaxLife = 8 });
	}

	void WorldHeavyFx()
	{
		Vector2 hitAt = SignImpact();
		TwHeavyCore(hitAt);
		Clang(-0.55f, 0.45f);
		float v = 0.4f * StandSounds.Regional(Projectile.Center);
		if (!Main.dedServ && v > 0.01f) SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Volume = v, Pitch = -0.6f, MaxInstances = 3 }, Projectile.Center);
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 f = Front;
		Vector2 imp = new(hitAt.X, Math.Max(hitAt.Y + 18f, Projectile.Center.Y + 30f));
		for (int i = 0; i < 14; i++)
		{
			Vector2 vel = new Vector2(f.X * Main.rand.NextFloat(-1.5f, 5f), -Main.rand.NextFloat(2.5f, 7f)) * sp;
			Dust d = Dust.NewDustPerfect(hitAt + Main.rand.NextVector2Circular(10f, 10f), i % 3 == 0 ? DustID.Iron : DustID.GoldCoin, vel, 0, default, Main.rand.NextFloat(0.8f, 1.2f)); TimeStopWorldFx.Mark(d);
			d.noGravity = frozen;
		}
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(hitAt, DustID.GoldFlame, Main.rand.NextVector2Circular(4.5f, 4.5f) * sp, 0, default, Main.rand.NextFloat(1.1f, 1.6f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 12; i++)
		{
			Dust d = Dust.NewDustPerfect(hitAt + Main.rand.NextVector2Circular(14f, 14f), DustID.Glass, new Vector2(f.X * Main.rand.NextFloat(-1f, 3.5f), -Main.rand.NextFloat(2f, 6f)) * sp, 0, default, 1.1f); TimeStopWorldFx.Mark(d);
		}
		for (int i = 0; i < 20; i++)
		{
			float side = f.X;
			Dust d = Dust.NewDustPerfect(imp + new Vector2(side * Main.rand.NextFloat(4f, 30f), Main.rand.NextFloat(-4f, 4f)), DustID.GoldFlame, new Vector2(side * Main.rand.NextFloat(4f, 11f), -Main.rand.NextFloat(0.5f, 3f)) * sp, 0, default, Main.rand.NextFloat(1.4f, 2f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 14; i++)
		{
			Dust d = Dust.NewDustPerfect(imp + new Vector2(Main.rand.NextFloat(-24f, 24f), 0f), DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), -Main.rand.NextFloat(3f, 8f)) * sp, 0, new Color(255, 60, 50), 1.1f); TimeStopWorldFx.Mark(d);
			d.noGravity = frozen;
		}
		clockA = 0f;
	}

	void SignBreakFx()
	{
		Clang(0.35f, 0.35f);
		if (Main.dedServ) return;
		Vector2 at = Projectile.Center + Front * 60f + new Vector2(0f, 34f);
		bool frozen = TimeStopSystem.Frozen;
		for (int i = 0; i < 18; i++)
		{
			Dust d = Dust.NewDustPerfect(at + Main.rand.NextVector2Circular(14f, 10f), DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-3f, 3f), -Main.rand.NextFloat(1f, 5f)) * (frozen ? 0.1f : 1f), 0, i % 3 == 0 ? Color.White : new Color(230, 40, 40), Main.rand.NextFloat(0.8f, 1.3f)); TimeStopWorldFx.Mark(d);
			d.noGravity = false;
		}
		for (int i = 0; i < 6; i++)
		{
			Dust d = Dust.NewDustPerfect(at, DustID.Iron, Main.rand.NextVector2Circular(3f, 3f) * (frozen ? 0.1f : 1f), 0, default, 1.1f); TimeStopWorldFx.Mark(d);
		}
	}

	void DrawWorldClock()
	{
		float cp = WeaponChargeP;
		clockA = cp >= 0f ? Math.Min(1f, clockA + 0.12f) : Math.Max(0f, clockA - 0.15f);
		if (clockA <= 0.01f || Main.dedServ) return;
		if (cp >= 0f) clockPos = SignBall();
		clockSpin += 0.05f + 0.35f * Math.Max(0f, cp);
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		Rectangle one = new(0, 0, 1, 1);
		Vector2 c = clockPos - Main.screenPosition;
		float p = Math.Max(0f, cp);
		float r = 16f + 10f * p;
		Color col = FinColor * (0.55f * clockA); col.A = 0;
		Color hot = Color.White * (0.7f * clockA); hot.A = 0;
		const int seg = 40;
		for (int i = 0; i < seg; i++)
		{
			float a = i * MathHelper.TwoPi / seg;
			Main.EntitySpriteDraw(px, c + a.ToRotationVector2() * r, one, col, a + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(MathHelper.TwoPi * r / seg + 1f, 2f), SpriteEffects.None, 0);
		}
		for (int h = 0; h < 12; h++)
		{
			float a = h * MathHelper.TwoPi / 12f;
			Main.EntitySpriteDraw(px, c + a.ToRotationVector2() * (r - 5f), one, h % 3 == 0 ? hot : col, a, new Vector2(0f, 0.5f), new Vector2(h % 3 == 0 ? 5f : 3f, 2f), SpriteEffects.None, 0);
		}
		Main.EntitySpriteDraw(px, c, one, hot, clockSpin * 4f - MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(r - 3f, 2f), SpriteEffects.None, 0);
		Main.EntitySpriteDraw(px, c, one, col, clockSpin * 0.33f - MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(r * 0.6f, 3f), SpriteEffects.None, 0);
		float r2 = r + 6f + 3f * (float)Math.Sin(tickCount * 0.4f);
		Color g = FinColor * (0.18f * clockA * (0.5f + 0.5f * p)); g.A = 0;
		for (int i = 0; i < seg; i++)
		{
			float a = i * MathHelper.TwoPi / seg;
			Main.EntitySpriteDraw(px, c + a.ToRotationVector2() * r2, one, g, a + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(MathHelper.TwoPi * r2 / seg + 1f, 4f), SpriteEffects.None, 0);
		}
	}
}
