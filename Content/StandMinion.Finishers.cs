using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion
{
	int impaleIdx = -1;
	int impaleDmg;
	readonly List<int> finHits = new();
	Vector2 finFrom, finTo;
	int finDir = 1;

	bool Mine2 => Projectile.owner == Main.myPlayer;

	void FinStrike(Player owner, NPC n, int dmg, float kb)
	{
		var sp = owner.GetModPlayer<StandPlayer>();
		var dc = sp.DmgClassFor(Kit.Id);
		int dir = n.Center.X >= owner.Center.X ? 1 : -1;
		var mods = n.GetIncomingStrikeModifiers(dc, dir);
		mods.ArmorPenetration += (int)(StandLevels.ArmorPen(sp.Level) * Kit.RushArmorPen);
		DamageColor.Strike(owner, n, mods.ToHitInfo(dmg, RollCrit(owner, dc), kb, true, owner.luck));
		StandFlask.OnSkillHit(owner, Kit.Id, n);
	}

	int KcSkillBleedDamage(Player owner) => KcBleedFor(owner);

	public static int KcBleedFor(Player owner)
	{
		var kit = KingCrimsonStand.Data;
		if (kit.Finisher == null) return 0;
		foreach (var st in kit.Finisher)
			if (st.Impale)
			{
				var sp = owner.GetModPlayer<StandPlayer>();
				float d = StandDamage.Total(owner, sp.DmgClassFor(StandId.KingCrimson)).ApplyTo(FinisherHitFor(kit, sp.Level, st));
				return Math.Max(1, (int)Math.Round(d * KcBleed.Pct));
			}
		return 0;
	}

	void KcFinisherFx(FinisherStep st)
	{
		if (st.Erase)
		{
			if (finT == st.Sheet.Ticks(1)) KcEraseFx(false);
			if (finT == st.Sheet.Ticks(4)) KcEraseFx(true);
		}
		if (st.Charge && finT == st.Ticks - 1) KcChargeDoneFx();
	}

	void KcImpaleHit(NPC t, FinisherStep st)
	{
		Player owner = Main.player[Projectile.owner];
		Vector2 arm = Projectile.Center + AtkDir * 46f;
		if (st.Impale)
		{
			KcImpaleFx(arm);
			Impact(-0.6f, 0.45f);
			if (!Mine2) return;
			impaleIdx = -1;
			if (t == null || !Valid(t)) return;
			impaleDmg = Projectile.damage;
			FinStrike(owner, t, Projectile.damage, 0f);
			if (!t.active) return;
			impaleIdx = t.whoAmI;
			int next = finStep + 1 < Kit.Finisher.Length ? Kit.Finisher[finStep + 1].Sheet.Ticks(Kit.Finisher[finStep + 1].HitFrame) : 0;
			int ticks = Math.Max(4, st.Ticks - finT + next);
			ChariotCut.Pin(impaleIdx, ticks, 1);
			Net.SendDashPin(Projectile.owner, new List<int> { impaleIdx }, ticks, 1);
		}
		else
		{
			Impact(-0.7f, 0.5f);
			KcRipFx(arm);
			if (!Mine2) return;
			NPC n = impaleIdx >= 0 && impaleIdx < Main.maxNPCs && Main.npc[impaleIdx].active ? Main.npc[impaleIdx] : null;
			if (n == null && t != null && Valid(t) && Vector2.Distance(t.Center, arm) < 140f) n = t;
			impaleIdx = -1;
			if (n == null) return;
			ChariotCut.Release(n);
			if (!Valid(n)) return;
			FinStrike(owner, n, Projectile.damage, st.Knockback);
			if (n.active) KcBleed.Apply(n, Math.Max(1, (int)Math.Round(impaleDmg * KcBleed.Pct)), Projectile.owner);
		}
	}

	void KcEraseFx(bool appear)
	{
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		Vector2 c = Projectile.Center;
		if (!appear)
		{
			AddGhost(c, 0.8f);
			for (int i = 0; i < 18; i++)
			{
				Dust d = Dust.NewDustPerfect(c + Main.rand.NextVector2Circular(16f, 30f), DustID.CrimsonTorch, Main.rand.NextVector2Circular(2.5f, 2.5f) * (frozen ? 0.15f : 1f), 0, default, 1.4f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			for (int i = 0; i < 6; i++)
			{
				Dust d = Dust.NewDustPerfect(c + Main.rand.NextVector2Circular(14f, 26f), DustID.Shadowflame, Vector2.Zero, 120, default, 1.2f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		else
		{
			Vector2 dir = AtkDir, f = c + dir * 38f;
			for (int i = 0; i < 16; i++)
			{
				float y = MathHelper.Lerp(-34f, 34f, i / 15f);
				Dust d = Dust.NewDustPerfect(f + new Vector2(Main.rand.NextFloat(-2f, 2f), y), DustID.FireworksRGB, dir * Main.rand.NextFloat(0.2f, 0.9f) * (frozen ? 0.3f : 1f), 0, i % 3 == 0 ? Color.White : Kit.AuraColor, 1f - Math.Abs(y) / 80f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			for (int s2 = -1; s2 <= 1; s2 += 2)
			{
				Dust d = Dust.NewDustPerfect(f + new Vector2(0f, s2 * 34f), DustID.Shadowflame, new Vector2(0f, s2 * 1.2f) * (frozen ? 0.2f : 1f), 100, default, 1.3f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
	}

	void KcChargeDoneFx()
	{
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		Vector2 dir = AtkDir, nrm = dir.RotatedBy(MathHelper.PiOver2);
		Vector2 fist = Projectile.Center + dir * 14f;
		for (int i = 0; i < 18; i++)
		{
			float u = MathHelper.Lerp(-1f, 1f, (i % 9) / 8f);
			float side = i < 9 ? 1f : -1f;
			Vector2 at = fist + dir * (u * 34f) + nrm * (side * (1f - u * u) * 14f);
			Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, (fist - at) * (frozen ? 0.02f : 0.11f), 0, i % 2 == 0 ? FinColor : Color.White, 1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(fist, DustID.CrimsonTorch, dir.RotatedByRandom(0.15f) * Main.rand.NextFloat(4f, 9f) * (frozen ? 0.15f : 1f), 0, default, 1.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		AddGhost(Projectile.Center, 0.7f);
	}

	void KcImpaleFx(Vector2 arm)
	{
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		Vector2 dir = AtkDir;
		for (int i = 0; i < 26; i++)
		{
			Dust d = Dust.NewDustPerfect(arm + dir * 20f, DustID.Blood, dir.RotatedByRandom(0.5f) * Main.rand.NextFloat(3f, 9f) * (frozen ? 0.1f : 1f), 0, default, Main.rand.NextFloat(1.2f, 1.9f)); TimeStopWorldFx.Mark(d);
		}
		for (int i = 0; i < 10; i++)
		{
			Dust d = Dust.NewDustPerfect(arm, DustID.CrimsonTorch, dir.RotatedByRandom(0.9f) * Main.rand.NextFloat(2f, 6f) * (frozen ? 0.1f : 1f), 0, default, 1.6f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void KcRipFx(Vector2 arm)
	{
		if (Main.dedServ) return;
		float v = 0.35f * StandSounds.Regional(arm);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item71 with { Volume = v, Pitch = -0.55f, MaxInstances = 3 }, arm);
		bool frozen = TimeStopSystem.Frozen;
		for (int i = 0; i < 30; i++)
		{
			Dust d = Dust.NewDustPerfect(arm + Main.rand.NextVector2Circular(10f, 10f), DustID.Blood, Main.rand.NextVector2Circular(7f, 7f) * (frozen ? 0.1f : 1f), 0, default, Main.rand.NextFloat(1.3f, 2f)); TimeStopWorldFx.Mark(d);
		}
		for (int i = 0; i < 16; i++)
		{
			float a = MathHelper.Lerp(-1.4f, 1.4f, i / 15f);
			Vector2 vv = AtkDir.RotatedBy(a) * 7f * (frozen ? 0.1f : 1f);
			Dust d = Dust.NewDustPerfect(Projectile.Center + AtkDir.RotatedBy(a) * 44f, DustID.CrimsonTorch, vv, 0, default, 1.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void KcStrongFx()
	{
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 dir = AtkDir, nrm = dir.RotatedBy(MathHelper.PiOver2);
		Vector2 imp = Projectile.Center + dir * 56f;
		Vector2 cut = (dir + nrm * (Main.rand.NextBool() ? 1.3f : -1.3f)).SafeNormalize(Vector2.UnitY);
		for (int i = 0; i < 16; i++)
		{
			float u = MathHelper.Lerp(-32f, 32f, i / 15f);
			Dust d = Dust.NewDustPerfect(imp + cut * u, i % 4 == 0 ? DustID.FireworksRGB : DustID.CrimsonTorch, cut * (u / 32f) * 1.5f * sp, 0, Color.White, i % 4 == 0 ? 0.9f : 1.5f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 6; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.CrimsonTorch, dir.RotatedByRandom(0.6f) * Main.rand.NextFloat(3f, 7f) * sp, 0, default, 1.5f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 3; i++)
		{
			Dust d = Dust.NewDustPerfect(imp + Main.rand.NextVector2Circular(12f, 12f), DustID.Shadowflame, Vector2.Zero, 120, default, 1.2f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		AddGhost(Projectile.Center + nrm * 6f, 0.4f);
		AddGhost(Projectile.Center - nrm * 6f, 0.4f);
	}

	void SpStrongFx()
	{
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 dir = AtkDir;
		Vector2 imp = Projectile.Center + dir * 60f, exit = imp + dir * 22f;
		for (int i = 0; i < 9; i++)
		{
			Dust d = Dust.NewDustPerfect(exit, DustID.FireworksRGB, dir.RotatedByRandom(0.28f) * Main.rand.NextFloat(3.5f, 8f) * sp, 0, i % 3 == 0 ? Color.White : FinColor, Main.rand.NextFloat(0.7f, 1f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		var pts = new Vector2[10];
		for (int k = 0; k < 10; k++)
			pts[k] = exit + (-MathHelper.PiOver2 + k * MathHelper.Pi / 5f).ToRotationVector2() * (k % 2 == 0 ? 13f : 5.5f);
		for (int k = 0; k < 10; k++)
		{
			Vector2 at = Vector2.Lerp(pts[k], pts[(k + 1) % 10], 0.5f);
			Dust d = Dust.NewDustPerfect(pts[k], DustID.FireworksRGB, (pts[k] - exit) * 0.1f * sp, 0, new Color(255, 240, 150), 0.85f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
			if (k % 2 == 0) continue;
			Dust e = Dust.NewDustPerfect(at, DustID.FireworksRGB, (at - exit) * 0.1f * sp, 0, new Color(255, 240, 150), 0.7f); TimeStopWorldFx.Mark(e);
			e.noGravity = true;
		}
		for (int i = 0; i < 3; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.PurpleTorch, dir.RotatedByRandom(0.4f) * Main.rand.NextFloat(3f, 7f) * sp, 0, default, 1.3f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 2; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(10f, 40f), Y = Main.rand.NextFloat(-14f, 14f), Len = Main.rand.NextFloat(50f, 80f), Life = 7, MaxLife = 7 });
	}

	void SpHeavyFx()
	{
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 dir = AtkDir;
		Vector2 imp = Projectile.Center + dir * 64f, exit = imp + dir * 36f;
		for (int i = 0; i < 26; i++)
		{
			Dust d = Dust.NewDustPerfect(exit, DustID.FireworksRGB, dir.RotatedByRandom(0.32f) * Main.rand.NextFloat(6f, 15f) * sp, 0, i % 3 == 0 ? Color.White : FinColor, Main.rand.NextFloat(0.9f, 1.4f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		var pts = new Vector2[10];
		for (int k = 0; k < 10; k++)
			pts[k] = exit + (-MathHelper.PiOver2 + k * MathHelper.Pi / 5f).ToRotationVector2() * (k % 2 == 0 ? 26f : 11f);
		for (int k = 0; k < 10; k++)
		{
			Vector2 a = pts[k], b = pts[(k + 1) % 10];
			for (int j = 0; j < 3; j++)
			{
				Vector2 at = Vector2.Lerp(a, b, j / 3f);
				Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, (at - exit) * 0.12f * sp, 0, new Color(255, 240, 150), 1.1f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		for (int i = 0; i < 8; i++)
		{
			Dust d = Dust.NewDustPerfect(exit, DustID.YellowStarDust, dir.RotatedByRandom(0.7f) * Main.rand.NextFloat(4f, 10f) * sp, 0, default, Main.rand.NextFloat(1.2f, 1.8f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 10; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.PurpleTorch, dir.RotatedByRandom(0.45f) * Main.rand.NextFloat(5f, 12f) * sp, 0, default, Main.rand.NextFloat(1.5f, 2.2f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 7; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(10f, 50f), Y = Main.rand.NextFloat(-24f, 24f), Len = Main.rand.NextFloat(100f, 170f), Life = 11, MaxLife = 11 });
		AddGhost(Projectile.Center - dir * 8f, 0.7f);
		AddGhost(Projectile.Center - dir * 22f, 0.45f);
		float v2 = 0.32f * StandSounds.Regional(imp);
		if (v2 > 0.01f) SoundEngine.PlaySound(SoundID.Item14 with { Volume = v2, Pitch = -0.35f, MaxInstances = 3 }, imp);
	}

	void TwHeavyCore(Vector2 imp)
	{
		if (Main.dedServ) return;
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		Vector2 dir = Front;
		for (int i = 0; i < 16; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, DustID.GoldFlame, dir.RotatedByRandom(0.55f) * Main.rand.NextFloat(5f, 13f) * sp, 0, default, Main.rand.NextFloat(1.4f, 2.1f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		float v2 = 0.32f * StandSounds.Regional(imp);
		if (v2 > 0.01f) SoundEngine.PlaySound(SoundID.Item14 with { Volume = v2, Pitch = -0.35f, MaxInstances = 3 }, imp);
	}

	int SfStart(int frame) => Kit.Finisher[0].Sheet.Ticks(frame);
	public float SilverFinCharge => Kit.DashFinisher && finStep >= 0 && finT < SfStart(3) ? finT / (float)Math.Max(1, SfStart(3)) : -1f;

	int finDash, finDashes;
	bool finBack;
	readonly System.Collections.Generic.Dictionary<int, int> finRepeat = new();
	int finWait;
	int netFinDash;
	bool netFinBack;

	void SilverFinTick(Player owner, NPC t)
	{
		var st = Kit.Finisher[0];
		if (!anim.Is(st.Sheet)) anim.Play(st.Sheet);
		finT++;
		int dashA = SfStart(3), hit = SfStart(st.HitFrame), chain = hit + 4, back = SfStart(9), end = st.Ticks;
		int lvl = owner.GetModPlayer<StandPlayer>().Level;
		float half = StandLevels.ChariotFinDashHalf(lvl);
		if (finT == 1)
		{
			finHits.Clear();
			finFrom = Projectile.Center; finTo = finFrom;
			finDir = facingRight ? 1 : -1;
			dashVec = new Vector2(finDir, 0f);
			finDash = 0; finDashes = StandLevels.ChariotFinDashes(lvl); finBack = false; finWait = 0; finRepeat.Clear();
		}
		if (finT < dashA)
		{
			NPC aim = t ?? curTarget;
			if (aim != null && Valid(aim)) SilverAim(aim);
			finFrom = Projectile.Center;
			DashChargeFx((float)finT / dashA);
			if (finT == dashA - 1) SilverGlint();
		}
		else if (finT == dashA) SilverDash(owner, t, lvl, half, hit);
		else if (finT < back)
		{
			Projectile.Center = finTo;
			Projectile.velocity = Vector2.Zero;
			if (finT == hit) SilverFinStrike(owner);
			if (finT == chain && !finBack && finDash < finDashes)
			{
				bool go = false, stop = false;
				if (Mine2) { go = t != null && Valid(t); stop = !go; }
				else if (netFinDash > finDash) go = true;
				else if (netFinBack || ++finWait > 30) stop = true;
				if (go) { finWait = 0; finT = dashA - 1; anim.Seek(3); }
				else if (stop) { finBack = true; if (finWait > 0) anim.Seek(anim.Frame); }
				else { finT--; anim.Hold(st.Sheet, anim.Frame); }
			}
		}
		else
		{
			Vector2 dest = curTarget != null && Valid(curTarget) ? AttackAnchor(curTarget) : IdleSpot(owner);
			float p = (finT - back) / (float)Math.Max(1, end - back);
			p = p * p * (3f - 2f * p);
			Vector2 prev = Projectile.Center;
			Projectile.Center = Vector2.Lerp(finTo, dest, p);
			Projectile.velocity = Vector2.Zero;
			drawRot *= 0.6f;
			if (finT % 2 == 0) AddGhost(prev, 0.45f);
		}
		if (finT >= dashA && finT < back) drawRot = facingRight ? dashVec.ToRotation() : dashVec.ToRotation() - MathHelper.Pi;
		if (finT >= end)
		{
			finStep = -1; finT = 0; rushTicks = 0; netIgnore = 30; drawRot = 0f;
			finDash = 0; finBack = false; netFinDash = 0; netFinBack = false;
			ScResetCombat();
			anim.Play(Kit.Idle);
			if (curTarget == null || !Valid(curTarget)) EndChariotCombat();
		}
	}

	void SilverDash(Player owner, NPC t, int lvl, float half, int hit)
	{
		NPC aim = t ?? curTarget;
		bool has = aim != null && Valid(aim);
		float maxLen = StandLevels.ChariotFinDashLen(lvl);
		float edge = 0f;
		if (has)
		{
			SilverAim(aim);
			edge = Math.Abs(dashVec.X) * aim.width * 0.5f + Math.Abs(dashVec.Y) * aim.height * 0.5f;
			if (Vector2.Distance(Projectile.Center, aim.Center) + edge + 90f > maxLen)
			{
				Vector2 old = Projectile.Center;
				combatSide = owner.Center.X >= aim.Center.X ? 1 : -1;
				atkCat = 0;
				Projectile.Center = AttackAnchor(aim);
				SilverBlinkFx(old, Projectile.Center);
				SilverAim(aim);
				edge = Math.Abs(dashVec.X) * aim.width * 0.5f + Math.Abs(dashVec.Y) * aim.height * 0.5f;
			}
		}
		finFrom = Projectile.Center;
		finTo = has ? aim.Center + dashVec * (edge + 90f) : finFrom + dashVec * Math.Min(200f, maxLen);
		lineFrom = finFrom; lineTo = finFrom; lineHalf = half; lineTicks = LineOpen;
		AddGhost(finFrom, 0.8f);
		if (!Main.dedServ)
		{
			float v = 0.3f * StandSounds.Regional(finFrom);
			if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item60 with { Volume = v, Pitch = 0.6f + 0.08f * finDash, MaxInstances = 3 }, finFrom);
		}
		Projectile.Center = finTo;
		Projectile.velocity = Vector2.Zero;
		DashStepFx(finFrom, finTo, half);
		finHits.Clear();
		FinPinSegment(finFrom, finTo, half, hit - finT + 1, has ? aim : null);
		finDash++;
	}

	void SilverBlinkFx(Vector2 from, Vector2 to)
	{
		Vector2 dv = to - from;
		bool right = dv.X >= 0f;
		AddGhostAs(from, Kit.DashFinal, 5, right, 0f, 1f);
		AddGhostAs(from + Vector2.Normalize(dv + new Vector2(0.01f, 0f)) * 10f, Kit.DashFinal, 5, right, 0f, 0.5f);
		SilverBurst(from, 10, 2.5f);
		SilverBurst(to, 12, 3f);
	}

	void SilverAim(NPC aim)
	{
		Vector2 d = aim.Center - Projectile.Center;
		if (d.LengthSquared() < 16f) return;
		dashVec = Vector2.Normalize(d);
		if (Math.Abs(dashVec.X) > 0.05f) finDir = dashVec.X > 0f ? 1 : -1;
		facingRight = finDir > 0;
	}

	void SilverGlint()
	{
		if (Main.dedServ) return;
		Vector2 tip = Projectile.Center + dashVec * 40f + new Vector2(0f, -6f);
		for (int k = 0; k < 4; k++)
		{
			Vector2 ray = (k * MathHelper.PiOver2).ToRotationVector2();
			float len = k % 2 == 0 ? 1f : 0.6f;
			for (int j = 1; j <= 5; j++)
			{
				Dust d = Dust.NewDustPerfect(tip + ray * j * 4f * len, DustID.FireworksRGB, ray * j * 0.5f * len, 0, j < 3 ? Color.White : Color.Lerp(Kit.AuraColor, Color.White, 0.5f), 1.1f - j * 0.12f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		float v = 0.3f * StandSounds.Regional(tip);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item71 with { Volume = v, Pitch = 0.95f, MaxInstances = 3 }, tip);
		AddGhost(Projectile.Center, 0.6f);
	}

	void FinPinSegment(Vector2 from, Vector2 to, float half, int ticks, NPC aim = null)
	{
		if (!Mine2) return;
		Vector2 a = from - dashVec * 30f, b = to + dashVec * 70f;
		Vector2 ab = b - a;
		var fresh = new List<int>();
		for (int i = 0; i < Main.maxNPCs && finHits.Count + fresh.Count < 12; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n) || finHits.Contains(i)) continue;
			float u = MathHelper.Clamp(Vector2.Dot(n.Center - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
			Vector2 onLine = a + ab * u;
			Vector2 near = new(MathHelper.Clamp(onLine.X, n.Hitbox.Left, n.Hitbox.Right), MathHelper.Clamp(onLine.Y, n.Hitbox.Top, n.Hitbox.Bottom));
			float u2 = MathHelper.Clamp(Vector2.Dot(near - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
			if (Vector2.Distance(near, a + ab * u2) <= half) fresh.Add(i);
		}
		if (aim != null && !finHits.Contains(aim.whoAmI) && !fresh.Contains(aim.whoAmI)) fresh.Add(aim.whoAmI);
		if (fresh.Count == 0) return;
		finHits.AddRange(fresh);
		ticks = Math.Max(2, ticks);
		ChariotCut.PinAll(fresh, ticks);
		Net.SendDashPin(Projectile.owner, fresh, ticks);
	}

	void SilverFinStrike(Player owner)
	{
		Slash(false);
		lineFrom = finFrom - dashVec * 20f; lineTo = finTo + dashVec * 30f; lineTicks = LineMax;
		if (!Main.dedServ)
		{
			float v = 0.3f * StandSounds.Regional(Projectile.Center);
			if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item71 with { Volume = v, Pitch = -0.15f, MaxInstances = 3 }, Projectile.Center);
			SilverTrail(finFrom, finTo);
		}
		if (!Mine2) return;
		foreach (int i in finHits)
		{
			NPC n = Main.npc[i];
			ChariotCut.Release(n);
			if (!Valid(n)) continue;
			finRepeat.TryGetValue(i, out int c);
			finRepeat[i] = c + 1;
			float m = StandLevels.ChariotFinRepeatMult[Math.Min(c, StandLevels.ChariotFinRepeatMult.Length - 1)];
			FinStrike(owner, n, Math.Max(1, (int)Math.Round(Projectile.damage * m)), Kit.Finisher[0].Knockback);
		}
		finHits.Clear();
	}
}
