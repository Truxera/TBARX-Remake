using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion
{
	enum ScPhase { Off, StanceIn, Stance, Counter, DashPrep, DashFinal }
	ScPhase sc;
	int scTimer;
	int scStep, scDone, scHitTick;
	bool scInAttack, scRush;
	NPC parryTarget;
	int parryType;
	bool parryLost;
	bool scTeleported;
	int scHitsDone;
	Vector2 dashVec = Vector2.UnitX;
	float drawRot;
	int dashAimTick = -1000;
	Vector2 dashFrom, dashTo;
	bool dashStruck;
	Vector2 dashPlayerFrom, dashPlayerPos;
	readonly List<int> dashHits = new();
	readonly HashSet<int> dashCutRoots = new(), dashShockRoots = new();
	static int Root(NPC n) => n.realLife >= 0 && n.realLife < Main.maxNPCs ? n.realLife : n.whoAmI;

	sealed class Ghost { public Vector2 Pos; public Sheet Sheet; public int Frame; public bool Right; public float Alpha, Rot; }
	readonly List<Ghost> ghosts = new();
	sealed class Streak { public float X, Y, Len, Life, MaxLife; }
	readonly List<Streak> streaks = new();

	static int ParryTicks => StandLevels.Ticks(StandLevels.ParrySeconds);
	bool ScLocksPlayer => sc == ScPhase.DashFinal || sc == ScPhase.DashPrep;
	Vector2 sentAim;
	public bool ParryReady => sc == ScPhase.Stance;

	bool ScSkill1(StandPlayer sp, bool remote)
	{
		if (!remote && sp.TpCooldown > 0) { sp.Deny(1); return false; }
		if (sc != ScPhase.Off || sp.FrozenInTime) return false;
		sc = ScPhase.StanceIn; scTimer = 0; inCombat = false; ScResetCombat(); streaks.Clear();
		anim.Play(Kit.Counter, false, 3);
		Play(Kit.SndParry, Kit.VolParry);
		return true;
	}

	bool ScSkill2(StandPlayer sp, bool remote)
	{
		if (!remote && sp.TsCooldown > 0) { sp.Deny(2); return false; }
		if (sc != ScPhase.Off || sp.FrozenInTime) return false;
		Player owner = Main.player[Projectile.owner];
		sc = ScPhase.DashPrep; inCombat = false; ScResetCombat(); streaks.Clear();
		if (tickCount - dashAimTick > 30) dashVec = new Vector2(owner.direction >= 0 ? 1f : -1f, 0f);
		if (Projectile.owner == Main.myPlayer)
		{
			Vector2 d = Main.MouseWorld - owner.Center;
			if (d.LengthSquared() > 4f) dashVec = Vector2.Normalize(d);
			Net.SendDashAim(Projectile.owner, dashVec);
		}
		anim.Play(Kit.DashPrep);
		Play(Kit.SndDashInto, Kit.VolDashInto);
		return true;
	}

	void ScForceEnd(StandPlayer sp)
	{
		if (sc == ScPhase.Off) return;
		sc = ScPhase.Off; ghosts.Clear();
		sp.LockPlayer = false;
	}

	void EndSc(StandPlayer sp, float cooldown, bool skill1)
	{
		sc = ScPhase.Off;
		if (skill1) sp.SetTpCooldown(cooldown); else sp.SetTsCooldown(cooldown);
		anim.Play(Kit.Idle);
	}

	void ChariotSkillState(Player owner, StandPlayer sp, int lvl)
	{
		switch (sc)
		{
			case ScPhase.StanceIn:
			case ScPhase.Stance:
				facingRight = owner.direction > 0;
				MoveSoft(owner.Center + new Vector2(owner.direction * 36f, -8f), 0.25f);
				if (sc == ScPhase.StanceIn)
				{
					if (anim.Finished) { sc = ScPhase.Stance; scTimer = ParryTicks; anim.Play(Kit.CounterLoop); StanceGlint(true); }
					break;
				}
				if (!anim.Is(Kit.CounterLoop)) anim.Play(Kit.CounterLoop);
				StanceGlint(false);
				if (Projectile.owner == Main.myPlayer)
				{
					Rectangle r = new((int)Projectile.Center.X - 22, (int)Projectile.Center.Y - 36, 44, 72);
					for (int i = 0; i < Main.maxNPCs; i++)
					{
						NPC n = Main.npc[i];
						if (n.active && !n.friendly && n.damage > 0 && n.lifeMax > 5 && n.Hitbox.Intersects(r)) { TriggerParry(owner, Valid(n) ? n : null); return; }
					}
				}
				if (--scTimer <= 0) EndSc(sp, StandLevels.ParryCooldown(lvl), true);
				break;
			case ScPhase.Counter: CounterState(owner, sp, lvl); break;
			case ScPhase.DashPrep:
			{
				bool held = sp.Skill2Held;
				if (Projectile.owner == Main.myPlayer)
				{
					Vector2 d = Main.MouseWorld - owner.Center;
					if (d.LengthSquared() > 4f)
					{
						Vector2 nv = Vector2.Normalize(d);
						if (Math.Abs(nv.X) > 0.05f) owner.direction = nv.X > 0f ? 1 : -1;
						bool changed = Vector2.Dot(nv, sentAim) < 0.995f;
						dashVec = nv;
						if (changed && (tickCount % 4 == 0 || !held)) { sentAim = nv; Net.SendDashAim(Projectile.owner, nv); }
					}
				}
				facingRight = DashRight(owner);
				float ang = dashVec.ToRotation();
				drawRot = facingRight ? ang : ang - MathHelper.Pi;
				MoveSoft(owner.Center + new Vector2(0f, -8f) + dashVec * 38f, 0.25f);
				bool prepDone = anim.Is(Kit.DashHold) || (anim.Is(Kit.DashPrep) && anim.Finished);
				if (!prepDone) { PlayOnce(Kit.DashPrep); DashChargeFx(anim.Frame / (float)Math.Max(1, Kit.DashPrep.Frames - 1)); }
				else if (held)
				{
					if (!anim.Is(Kit.DashHold)) anim.Play(Kit.DashHold);
					DashChargeFx(1f);
				}
				else
				{
					if (Projectile.owner == Main.myPlayer) { sentAim = dashVec; Net.SendDashAim(Projectile.owner, dashVec); }
					StartDashFinal(owner, lvl);
				}
				break;
			}
			case ScPhase.DashFinal: DashFinalState(owner, sp, lvl); break;
		}
	}

	public bool TryParry(Player.HurtInfo info)
	{
		if (sc != ScPhase.Stance || Projectile.owner != Main.myPlayer) return false;
		Player owner = Main.player[Projectile.owner];
		NPC t = null;
		int ni = info.DamageSource.SourceNPCIndex;
		if (ni >= 0 && ni < Main.maxNPCs && Valid(Main.npc[ni])) t = Main.npc[ni];
		else t = NearestEnemy(owner.Center, CutReach(0));
		TriggerParry(owner, t, info.HitDirection);
		return true;
	}

	NPC NearestEnemy(Vector2 from, float reach)
	{
		NPC best = null; float bd = reach;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n)) continue;
			float d = Vector2.Distance(from, n.Center);
			if (d < bd) { bd = d; best = n; }
		}
		return best;
	}

	void TriggerParry(Player owner, NPC t, int hitDir = 0)
	{
		BeginCounter(t);
		int dir = hitDir != 0 ? hitDir : t != null ? (owner.Center.X >= t.Center.X ? 1 : -1) : -owner.direction;
		owner.RemoveAllGrapplingHooks();
		owner.velocity = new Vector2(dir * 11f, -7f);
		owner.fallStart = (int)(owner.position.Y / 16f);
		owner.immune = true;
		owner.immuneNoBlink = false;
		owner.immuneTime = Math.Max(owner.immuneTime, StandLevels.ParryImmuneTicks);
		Net.SendParryDo(Projectile.owner, t?.whoAmI ?? -1);
	}

	public void RemoteParryDo(int target)
	{
		if (Projectile.owner == Main.myPlayer) return;
		BeginCounter(target >= 0 && target < Main.maxNPCs && Main.npc[target].active ? Main.npc[target] : null);
	}

	void BeginCounter(NPC t)
	{
		sc = ScPhase.Counter; parryTarget = t; parryType = t?.type ?? -1; parryLost = t == null; scTeleported = false; scHitsDone = 0;
		anim.Play(Kit.Circle);
		Play(Kit.SndParryHit, Kit.VolParryHit);
		ParryClash();
	}

	Vector2 CounterSpot(Player owner, NPC t, out int side)
	{
		side = Math.Sign(owner.Center.X - t.Center.X);
		if (side == 0) side = -owner.direction;
		return t.Center + new Vector2(side * (Math.Min(t.width * 0.5f, 60f) + 34f), -4f);
	}

	void CounterState(Player owner, StandPlayer sp, int lvl)
	{
		if (!parryLost && (parryTarget == null || !parryTarget.active || parryTarget.type != parryType || parryTarget.life <= 0)) parryLost = true;
		NPC t = !parryLost && Valid(parryTarget) ? parryTarget : null;
		PlayOnce(Kit.Circle);
		if (!scTeleported)
		{
			if (t != null) facingRight = t.Center.X > Projectile.Center.X;
			MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 36f, -8f), 0.25f);
			if (anim.Frame >= Kit.CircleTeleportFrame)
			{
				scTeleported = true;
				if (t != null)
				{
					Vector2 from = Projectile.Center;
					Vector2 to = CounterSpot(owner, t, out int side);
					AddGhost(from, 0.8f);
					SilverBurst(from, 18, 4f);
					SilverTrail(from, to);
					Projectile.Center = to;
					facingRight = side < 0;
					SilverBurst(to, 22, 5f);
				}
			}
		}
		else if (t != null)
		{
			Vector2 to = CounterSpot(owner, t, out int side);
			MoveSoft(to, 0.5f);
			facingRight = side < 0;
		}
		if (scHitsDone < Kit.CircleHits.Length && anim.Frame >= Kit.CircleHits[scHitsDone])
		{
			scHitsDone++;
			CircleHit(owner, t);
		}
		if (anim.Finished) EndSc(sp, StandLevels.ParryCooldown(lvl), true);
	}

	void CircleHit(Player owner, NPC t)
	{
		Play(Kit.SndParryHit, Kit.VolParryHit);
		if (t == null) return;
		if (!Main.dedServ)
		{
			Vector2 ec0 = CircleCenter();
			for (int i = 0; i < 16; i++)
			{
				float a = i / 16f * MathHelper.TwoPi;
				Vector2 on = ec0 + new Vector2((float)Math.Cos(a) * 100f, (float)Math.Sin(a) * 44f);
				Dust d = Dust.NewDustPerfect(on, DustID.FireworksRGB, new Vector2(-(float)Math.Sin(a), (float)Math.Cos(a) * 0.45f) * 3f * (facingRight ? 1f : -1f), 0, Color.Lerp(Kit.AuraColor, Color.White, 0.5f), 0.8f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			for (int i = 0; i < 14; i++)
			{
				float a = Main.rand.NextFloat(MathHelper.TwoPi);
				Dust d = Dust.NewDustPerfect(t.Center + a.ToRotationVector2() * Main.rand.NextFloat(10f, 26f), DustID.FireworksRGB, a.ToRotationVector2() * Main.rand.NextFloat(3f, 7f), 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.6f)), Main.rand.NextFloat(0.9f, 1.3f)); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			for (int k = 0; k < 2; k++)
				streaks.Add(new Streak { X = Main.rand.NextFloat(-10f, 30f), Y = Main.rand.NextFloat(-18f, 18f), Len = Main.rand.NextFloat(70f, 110f), Life = 8, MaxLife = 8 });
			if (Projectile.owner == Main.myPlayer)
				Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(t.Center, Main.rand.NextVector2Unit(), 3.5f, 10f, 8, 1200f, "TBARX_SCParry"));
		}
		if (Projectile.owner != Main.myPlayer) return;
		int dmg = Math.Max(1, (int)Math.Round(punchDmg * StandLevels.ParryHitMult));
		var dc = owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id);
		int dir = t.Center.X >= owner.Center.X ? 1 : -1;
		DamageColor.Strike(owner, t, t.CalculateHitInfo(dmg, dir, RollCrit(owner, dc), 5f, dc, true));
		StandFlask.OnSkillHit(owner, Kit.Id, t);
		Vector2 ec = CircleCenter();
		const float rx = 104f, ry = 48f;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (n == t || !Valid(n)) continue;
			Vector2 near = new(MathHelper.Clamp(ec.X, n.Hitbox.Left, n.Hitbox.Right), MathHelper.Clamp(ec.Y, n.Hitbox.Top, n.Hitbox.Bottom));
			float dx = (near.X - ec.X) / rx, dy = (near.Y - ec.Y) / ry;
			if (dx * dx + dy * dy > 1f) continue;
			int d2 = n.Center.X >= owner.Center.X ? 1 : -1;
			DamageColor.Strike(owner, n, n.CalculateHitInfo(dmg, d2, RollCrit(owner, dc), 5f, dc, true));
			StandFlask.OnSkillHit(owner, Kit.Id, n);
		}
	}

	Vector2 CircleCenter() => Projectile.Center + new Vector2((facingRight ? 1f : -1f) * 38f, 0f);

	bool DashRight(Player owner) => Math.Abs(dashVec.X) > 0.05f ? dashVec.X > 0f : owner.direction > 0;

	public void RemoteDashAim(Vector2 v)
	{
		if (Projectile.owner == Main.myPlayer || v.LengthSquared() < 0.01f) return;
		dashVec = Vector2.Normalize(v);
		dashAimTick = tickCount;
	}

	static float DashHalfWidth(int lvl) => MathHelper.Lerp(40f, 72f, StandLevels.Frac(lvl));

	Vector2 lineFrom, lineTo;
	float lineHalf;
	int lineTicks;
	const int LineMax = 30;
	const int LineOpen = 20;

	Vector2 FindDashSpot(Player owner, Vector2 targetCenter)
	{
		float dist = Vector2.Distance(owner.Center, targetCenter);
		for (float back = 0f; back <= dist; back += 8f)
		{
			Vector2 pos = targetCenter - dashVec * back - owner.Size / 2f;
			if (!Collision.SolidCollision(pos, owner.width, owner.height)) return pos;
			Vector2 up = pos - new Vector2(0f, 16f);
			if (!Collision.SolidCollision(up, owner.width, owner.height)) return up;
		}
		return owner.position;
	}

	void DashStartFx(Player owner, float half)
	{
		lineFrom = dashPlayerFrom; lineTo = dashPlayerFrom; lineHalf = half; lineTicks = LineOpen;
		SilverBurst(dashPlayerFrom, 20, 4f);
		if (Main.dedServ) return;
		Terraria.Audio.SoundEngine.PlaySound(SoundID.Item60 with { Volume = 0.3f, Pitch = 0.6f }, dashPlayerFrom);
		if (Projectile.owner == Main.myPlayer)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(owner.Center, dashVec, 5f, 12f, 12, 1600f, "TBARX_SCDash"));
	}

	void DashStepFx(Vector2 from, Vector2 to, float half)
	{
		lineTo = to + dashVec * 60f; lineTicks = LineOpen;
		if (Main.dedServ) return;
		AddGhost(Projectile.Center, 0.7f);
		SilverTrail(from, to);
		Vector2 path = to - from;
		int m = Math.Clamp((int)(path.Length() / 14f), 2, 10);
		for (int i = 0; i < m; i++)
		{
			Vector2 at = from + path * ((i + Main.rand.NextFloat()) / m);
			for (int s2 = -1; s2 <= 1; s2 += 2)
				wisps.Add(new Wisp { Base = at, Side = s2, Half = half * Main.rand.NextFloat(0.94f, 1f), Speed = Main.rand.NextFloat(0.05f, 0.075f), Len = Main.rand.NextFloat(36f, 70f), Dir = dashVec });
		}
		if (wisps.Count > 240) wisps.RemoveRange(0, wisps.Count - 240);
	}

	Vector2 shockPos, shockDir; float shockR; int shockT = -1;
	const int ShockTicks = 24;

	void ShockFx(Vector2 at, float r)
	{
		shockPos = at; shockR = r; shockDir = dashVec; shockT = 0;
		if (Main.dedServ) return;
		int m = 26;
		for (int i = 0; i < m; i++)
		{
			Vector2 rd = (MathHelper.TwoPi * (i + Main.rand.NextFloat(0.8f)) / m).ToRotationVector2();
			wisps.Add(new Wisp { Base = at, Side = 1f, Half = r * Main.rand.NextFloat(0.9f, 1f), Speed = Main.rand.NextFloat(0.06f, 0.085f), Len = Main.rand.NextFloat(22f, 38f), Dir = rd.RotatedBy(-MathHelper.PiOver2) });
		}
		if (wisps.Count > 260) wisps.RemoveRange(0, wisps.Count - 260);
		Point tp = (at + new Vector2(0f, 24f)).ToTileCoordinates();
		if (WorldGen.SolidTile(tp.X, tp.Y) || WorldGen.SolidTile(tp.X, tp.Y + 1))
			for (int i = 0; i < 14; i++)
			{
				Dust d = Dust.NewDustPerfect(new Vector2(at.X + Main.rand.NextFloat(-r, r), tp.Y * 16f - 2f), DustID.Smoke, new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-2.2f, -0.6f)), 120, Color.White, Main.rand.NextFloat(0.9f, 1.4f)); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
	}

	void DrawShock()
	{
		if (shockT < 0) return;
		float p = shockT / (float)ShockTicks;
		float e = 1f - (1f - p) * (1f - p) * (1f - p);
		float fade = Math.Min(1f, (1f - p) / 0.45f);
		float r = shockR * (0.35f + 0.65f * e);
		int seg = 40;
		Color glow = Kit.AuraColor * (0.4f * fade); glow.A = 0;
		Color core = Color.White * (0.8f * fade); core.A = 0;
		for (int i = 0; i < seg; i++)
		{
			float a0 = MathHelper.TwoPi * i / seg, a1 = MathHelper.TwoPi * (i + 1.35f) / seg;
			Vector2 p0 = shockPos + a0.ToRotationVector2() * r, p1 = shockPos + a1.ToRotationVector2() * r;
			DrawSoftLine(p0, p1, 10f + 14f * e, glow);
			DrawSoftLine(p0, p1, 2.5f + 1.5f * (1f - e), core);
		}
		if (p > 0.15f)
		{
			float p2 = (p - 0.15f) / 0.85f, e2 = 1f - (1f - p2) * (1f - p2);
			float r2 = shockR * (0.25f + 0.55f * e2);
			Color c2 = Color.White * (0.3f * fade); c2.A = 0;
			for (int i = 0; i < seg; i += 2)
			{
				float a0 = MathHelper.TwoPi * i / seg, a1 = MathHelper.TwoPi * (i + 2.4f) / seg;
				DrawSoftLine(shockPos + a0.ToRotationVector2() * r2, shockPos + a1.ToRotationVector2() * r2, 3f, c2);
			}
		}
		float back = shockDir.ToRotation() + MathHelper.Pi;
		for (int k = 0; k < 3; k++)
		{
			float rk = shockR * (0.45f + 0.28f * k) * (0.4f + 0.6f * e);
			Color ck = Color.Lerp(Kit.AuraColor, Color.White, 0.5f) * (0.5f * fade * (1f - 0.25f * k)); ck.A = 0;
			int n = 9;
			for (int i = 0; i < n; i++)
			{
				float a0 = back + MathHelper.Lerp(-0.85f, 0.85f, i / (float)n), a1 = back + MathHelper.Lerp(-0.85f, 0.85f, (i + 1.3f) / n);
				Vector2 o = shockDir * (shockR * 0.25f * k);
				DrawSoftLine(shockPos - o + a0.ToRotationVector2() * rk, shockPos - o + a1.ToRotationVector2() * rk, 5f, ck);
			}
		}
	}

	sealed class Wisp { public Vector2 Base, Dir; public float Side, Half, T, Speed, Len; }
	readonly List<Wisp> wisps = new();

	static Texture2D softLine;
	static Texture2D SoftLine()
	{
		if (softLine != null && !softLine.IsDisposed) return softLine;
		const int w = 64, h = 16;
		var data = new Color[w * h];
		for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
			{
				float u = x / (w - 1f) * 2f - 1f, v = y / (h - 1f) * 2f - 1f;
				float a = (1f - u * u) * (float)Math.Exp(-v * v * 5f);
				data[y * w + x] = new Color(a, a, a, a);
			}
		softLine = new Texture2D(Main.graphics.GraphicsDevice, w, h);
		softLine.SetData(data);
		return softLine;
	}

	void DrawSoftLine(Vector2 from, Vector2 to, float thick, Color c)
	{
		Texture2D t = SoftLine();
		Vector2 d = to - from;
		float len = d.Length();
		if (len < 1f) return;
		Main.EntitySpriteDraw(t, (from + to) / 2f - Main.screenPosition, null, c, d.ToRotation(), new Vector2(t.Width / 2f, t.Height / 2f), new Vector2(len / t.Width, thick / t.Height), SpriteEffects.None, 0);
	}

	void DashEndFx(Player owner)
	{
		lineTicks = LineOpen;
		SilverBurst(Projectile.Center, 30, 7f);
		if (!Main.dedServ && Projectile.owner == Main.myPlayer)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(owner.Center, dashVec, 7f, 12f, 16, 1600f, "TBARX_SCDashEnd"));
	}

	float ChariotDashDistance(int lvl) => StandLevels.RangeTiles(lvl, Kit.MaxRangeTiles, Kit.MinRangeTiles) * 16f * StandLevels.ChariotDashRangeMult;

	const float DashSpeed = 96f;
	bool dashMoving, dashMoved;
	int dashMoveTick, dashMoveTotal;
	Vector2 dashPlayerTo;
	Vector2 StandOnDash(Vector2 playerCenter) => playerCenter + new Vector2(0f, -8f) + dashVec * 10f;

	void StartDashFinal(Player owner, int lvl)
	{
		sc = ScPhase.DashFinal;
		anim.Play(Kit.DashFinal);
		Play(Kit.SndDashFinal, Kit.VolDashFinal);
		dashFrom = Projectile.Center;
		dashPlayerFrom = owner.Center;
		dashPlayerPos = FindDashSpot(owner, owner.Center + dashVec * ChariotDashDistance(lvl));
		dashPlayerTo = dashPlayerPos + owner.Size / 2f;
		dashTo = dashPlayerTo + new Vector2(0f, -8f) + dashVec * (38f - 45f);
		dashMoveTotal = Math.Clamp((int)Math.Ceiling(Vector2.Distance(dashPlayerFrom, dashPlayerTo) / DashSpeed), 3, 14);
		dashMoving = dashMoved = dashStruck = false;
		dashMoveTick = 0;
		dashHits.Clear(); dashCutRoots.Clear(); dashShockRoots.Clear();
	}

	void DashFinalState(Player owner, StandPlayer sp, int lvl)
	{
		facingRight = DashRight(owner);
		float ang = dashVec.ToRotation();
		drawRot = facingRight ? ang : ang - MathHelper.Pi;
		PlayOnce(Kit.DashFinal);
		bool mine = Projectile.owner == Main.myPlayer;
		sp.DashInvuln = 3;
		if (mine)
		{
			owner.immune = true; owner.immuneNoBlink = true;
			owner.immuneTime = Math.Max(owner.immuneTime, 2);
		}
		float half = DashHalfWidth(lvl);
		if (!dashMoving && !dashMoved && anim.Frame >= Kit.DashMoveFrame)
		{
			dashMoving = true; dashMoveTick = 0;
			anim.Hold(Kit.DashFinal, Kit.DashMoveFrame);
			if (mine) owner.RemoveAllGrapplingHooks();
			DashStartFx(owner, half);
			ShockFx(dashPlayerFrom, StandLevels.ChariotShockRadius(lvl));
			if (mine) DashShock(owner, lvl, half);
		}
		if (dashMoving)
		{
			Vector2 prev = Vector2.Lerp(dashPlayerFrom, dashPlayerTo, dashMoveTick / (float)dashMoveTotal);
			dashMoveTick++;
			float p = dashMoveTick / (float)dashMoveTotal;
			Vector2 c = Vector2.Lerp(dashPlayerFrom, dashPlayerTo, p);
			if (mine)
			{
				owner.position = c - owner.Size / 2f;
				owner.velocity = Vector2.Zero;
				owner.fallStart = (int)(owner.position.Y / 16f);
				if (Net.MP) NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, owner.whoAmI);
			}
			Projectile.Center = StandOnDash(c);
			DashStepFx(prev, c, half);
			DashPinSegment(prev, c, half);
			if (dashMoveTick >= dashMoveTotal)
			{
				dashMoving = false; dashMoved = true;
				if (mine) { owner.position = dashPlayerPos; Net.SyncTeleport(owner); }
				Projectile.Center = dashTo;
				anim.Play(Kit.DashFinal);
				anim.Frame = Kit.DashMoveFrame + 1;
				DashEndFx(owner);
			}
			return;
		}
		Projectile.Center = dashMoved ? dashTo : dashFrom;
		if (dashMoved && mine) { owner.position = dashPlayerPos; owner.velocity = Vector2.Zero; owner.fallStart = (int)(owner.position.Y / 16f); }
		if (dashMoved && !dashStruck && anim.Frame >= Kit.DashHitFrame)
		{
			dashStruck = true;
			DashStrike(owner);
		}
		if (dashMoved && anim.Finished)
		{
			if (mine) { owner.immuneNoBlink = false; owner.immuneTime = Math.Max(owner.immuneTime, 60); }
			sp.LockPlayer = false;
			EndSc(sp, StandLevels.ChariotDashCooldown(lvl), false);
		}
	}

	void DashPinSegment(Vector2 from, Vector2 to, float half)
	{
		if (Projectile.owner != Main.myPlayer) return;
		Vector2 a = from - dashVec * 20f, b = to + dashVec * 100f;
		Vector2 ab = b - a;
		var fresh = new List<int>();
		for (int i = 0; i < Main.maxNPCs && dashHits.Count + fresh.Count < 80; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n) || dashHits.Contains(i) || dashShockRoots.Contains(Root(n))) continue;
			float t = MathHelper.Clamp(Vector2.Dot(n.Center - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
			Vector2 onLine = a + ab * t;
			Vector2 near = new(MathHelper.Clamp(onLine.X, n.Hitbox.Left, n.Hitbox.Right), MathHelper.Clamp(onLine.Y, n.Hitbox.Top, n.Hitbox.Bottom));
			float t2 = MathHelper.Clamp(Vector2.Dot(near - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
			if (Vector2.Distance(near, a + ab * t2) <= half) fresh.Add(i);
		}
		if (fresh.Count == 0) return;
		dashHits.AddRange(fresh);
		int ticks = Math.Max(2, (dashMoveTotal - dashMoveTick) + Kit.DashFinal.Ticks(Kit.DashHitFrame) - Kit.DashFinal.Ticks(Kit.DashMoveFrame + 1));
		ChariotCut.PinAll(fresh, ticks);
		Net.SendDashPin(Projectile.owner, fresh, ticks);
	}

	static bool InBand(NPC n, Vector2 a, Vector2 b, float half)
	{
		Vector2 ab = b - a;
		float t = MathHelper.Clamp(Vector2.Dot(n.Center - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
		Vector2 onLine = a + ab * t;
		Vector2 near = new(MathHelper.Clamp(onLine.X, n.Hitbox.Left, n.Hitbox.Right), MathHelper.Clamp(onLine.Y, n.Hitbox.Top, n.Hitbox.Bottom));
		float t2 = MathHelper.Clamp(Vector2.Dot(near - a, ab) / Math.Max(1f, ab.LengthSquared()), 0f, 1f);
		return Vector2.Distance(near, a + ab * t2) <= half;
	}

	void DashShock(Player owner, int lvl, float half)
	{
		Vector2 a = dashPlayerFrom - dashVec * 20f, b = dashPlayerTo + dashVec * 100f;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (Valid(n) && InBand(n, a, b, half)) dashCutRoots.Add(Root(n));
		}
		float r = StandLevels.ChariotShockRadius(lvl);
		Vector2 c = dashPlayerFrom;
		int dmg = Math.Max(1, (int)Math.Round(punchDmg * StandLevels.ChariotDashMult * StandLevels.ChariotShockMult));
		var dc = owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id);
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n)) continue;
			int root = Root(n);
			if (dashCutRoots.Contains(root) || dashShockRoots.Contains(root)) continue;
			Vector2 near = new(MathHelper.Clamp(c.X, n.Hitbox.Left, n.Hitbox.Right), MathHelper.Clamp(c.Y, n.Hitbox.Top, n.Hitbox.Bottom));
			if (Vector2.Distance(near, c) > r) continue;
			dashShockRoots.Add(root);
			int dir = n.Center.X >= c.X ? 1 : -1;
			var hit = n.CalculateHitInfo(dmg, dir, RollCrit(owner, dc), StandLevels.ChariotShockKnockback, dc, true);
			DamageColor.Strike(owner, n, hit);
			StandFlask.OnSkillHit(owner, Kit.Id, n);
		}
	}

	static bool RollCrit(Player owner, DamageClass dc) => dc != DamageClass.Summon && Main.rand.Next(100) < owner.GetTotalCritChance(dc);

	void DashStrike(Player owner)
	{
		if (!Main.dedServ && Projectile.owner == Main.myPlayer && dashHits.Count > 0)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(owner.Center, Main.rand.NextVector2Unit(), 7f, 14f, 16, 2000f, "TBARX_SCCut"));
		if (Projectile.owner != Main.myPlayer) return;
		int dmg = Math.Max(1, (int)Math.Round(punchDmg * StandLevels.ChariotDashMult));
		var dc = owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id);
		foreach (int i in dashHits)
		{
			NPC n = Main.npc[i];
			ChariotCut.Release(n);
			if (!Valid(n)) continue;
			var hit = n.CalculateHitInfo(dmg, n.Center.X >= owner.Center.X ? 1 : -1, RollCrit(owner, dc), 6f, dc, true);
			DamageColor.Strike(owner, n, hit);
			StandFlask.OnSkillHit(owner, Kit.Id, n);
		}
	}

	void ScResetCombat() { scStep = 0; scDone = 0; scInAttack = false; scRush = false; scTimer = 0; }

	void ChariotAttack(NPC t)
	{
		bool has = t != null;
		if (!scInAttack)
		{
			if (!has) { EndChariotCombat(); return; }
			scInAttack = true; scTimer = 0;
			Sheet sh = (scRush ? Kit.ThrustsRush : Kit.Thrusts)[scStep];
			anim.Play(sh);
			scHitTick = (int)Math.Ceiling(Kit.ThrustHit[scStep] * sh.Tpf);
		}
		else scTimer++;
		if (has) { Vector2 d = t.Center - Projectile.Center; if (d.LengthSquared() > 1f) rushDir = Vector2.Normalize(d); }
		int period = scRush ? StandLevels.ChariotRushPeriod : StandLevels.PunchTicks;
		if (scTimer == scHitTick) { hitActive = 2; HitSparks(); ThrustFx(); Slash(scRush); }
		if (scRush)
		{
			RushFx();
			if (has && ++rushTicks >= Kit.FinisherAfterTicks && Kit.Finisher != null && Projectile.owner == Main.myPlayer) { StartFinisher(); return; }
		}
		if (scTimer >= period - 1)
		{
			scInAttack = false;
			scStep = (scStep + 1) % 3;
			if (!scRush && ++scDone >= AttackCycle.PunchesPerCycle) { scRush = true; scTimer = 0; rushTicks = 0; }
			if (!has) EndChariotCombat();
		}
	}

	void EndChariotCombat()
	{
		inCombat = false; curTarget = null; ScResetCombat(); fists.Clear();
		anim.Play(Kit.Idle);
	}

	void ThrustFx()
	{
		if (Main.dedServ) return;
		int n = scRush ? 2 : 1;
		for (int i = 0; i < n; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(10f, 40f), Y = Main.rand.NextFloat(-14f, 14f), Len = Main.rand.NextFloat(50f, 90f), Life = 7, MaxLife = 7 });
	}

	void RushFx()
	{
		if (Main.dedServ) return;
		if (tickCount % 3 == 0) AddGhost(Projectile.Center + Main.rand.NextVector2Circular(8f, 4f), 0.45f);
		if (streaks.Count < 14 && Main.rand.NextBool(2))
			streaks.Add(new Streak { X = Main.rand.NextFloat(0f, 50f), Y = Main.rand.NextFloat(-26f, 26f), Len = Main.rand.NextFloat(40f, 80f), Life = 6, MaxLife = 6 });
		if (Main.rand.NextBool(3))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(20f, 30f), DustID.FireworksRGB, new Vector2(0f, -0.6f), 0, Color.Lerp(Kit.AuraColor, Color.White, 0.5f), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		float dir = facingRight ? 1f : -1f;
		if (Main.rand.NextBool(2))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center + new Vector2(Main.rand.NextFloat(-14f, 10f) * dir, Main.rand.NextFloat(-30f, 20f)), DustID.TintableDustLighted, Vector2.Zero, 0, Color.White, Main.rand.NextFloat(0.6f, 1f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true; d.fadeIn = 0.4f;
		}
		if (tickCount % 3 == 0)
		{
			Vector2 at = Projectile.Center + new Vector2(dir * Main.rand.NextFloat(18f, 40f), Main.rand.NextFloat(-26f, 22f));
			Vector2 fwd = new Vector2(dir, Main.rand.NextFloat(-0.12f, 0.12f));
			for (int j = 0; j < 5; j++)
			{
				Dust d = Dust.NewDustPerfect(at + fwd * (j * 7f), DustID.FireworksRGB, fwd * (7f + j * 1.2f), 0, j >= 3 ? Color.White : Color.Lerp(Kit.AuraColor, Color.White, 0.4f), 0.75f - j * 0.05f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		if (tickCount % 5 == 0)
			for (int i = 0; i < 3; i++)
			{
				Dust d = Dust.NewDustPerfect(Projectile.Center + new Vector2(-10f * dir, Main.rand.NextFloat(-22f, 18f)), DustID.Cloud, new Vector2(-Main.rand.NextFloat(2.5f, 4.5f) * dir, Main.rand.NextFloat(-0.4f, 0.4f)), 160, Color.Lerp(Kit.AuraColor, Color.White, 0.5f), 0.9f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		Lighting.AddLight(Projectile.Center, Kit.AuraColor.ToVector3() * 0.45f);
	}

	void MeleeRushFx(bool hit)
	{
		if (Main.dedServ) return;
		if (tickCount % 4 == 0) AddGhost(Projectile.Center + Main.rand.NextVector2Circular(6f, 4f), 0.4f);
		if (streaks.Count < 12 && Main.rand.NextBool(2))
			streaks.Add(new Streak { X = Main.rand.NextFloat(10f, 40f), Y = Main.rand.NextFloat(-30f, 30f), Len = Main.rand.NextFloat(34f, 64f), Life = 5, MaxLife = 5 });
		if (!hit) return;
		Vector2 imp = Projectile.Center + rushDir * 62f + Main.rand.NextVector2Circular(14f, 14f);
		bool frozen = TimeStopSystem.Frozen;
		for (int i = 0; i < 6; i++)
		{
			Vector2 v = (i / 6f * MathHelper.TwoPi + Main.rand.NextFloat(0.5f)).ToRotationVector2() * (frozen ? 0.4f : 3.2f);
			Dust d = Dust.NewDustPerfect(imp, DustID.FireworksRGB, v, 0, Color.Lerp(Kit.AuraColor, Color.White, 0.35f), 0.75f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		switch (Kit.Id)
		{
			case StandId.StarPlatinum:
				if (Main.rand.NextBool(2))
				{
					Dust d = Dust.NewDustPerfect(imp, DustID.PurpleTorch, Main.rand.NextVector2Circular(3f, 3f) + rushDir * 2f, 0, default, 1.4f); TimeStopWorldFx.Mark(d);
					d.noGravity = true;
				}
				if (Main.rand.NextBool(3))
				{
					Dust d = Dust.NewDustPerfect(imp, DustID.YellowStarDust, rushDir.RotatedByRandom(0.9f) * Main.rand.NextFloat(2f, 5f), 0, default, 1f); TimeStopWorldFx.Mark(d);
					d.noGravity = true;
				}
				break;
			case StandId.TheWorld:
				for (int i = 0; i < 2; i++)
				{
					Dust d = Dust.NewDustPerfect(imp, DustID.GoldFlame, rushDir.RotatedByRandom(1.1f) * Main.rand.NextFloat(2f, 6f), 0, default, 1.3f); TimeStopWorldFx.Mark(d);
					d.noGravity = true;
				}
				break;
			case StandId.KingCrimson:
				{
					Dust d = Dust.NewDustPerfect(imp, DustID.CrimsonTorch, rushDir.RotatedByRandom(1f) * Main.rand.NextFloat(2f, 5f), 0, default, 1.4f); TimeStopWorldFx.Mark(d);
					d.noGravity = true;
					if (Main.rand.NextBool(3)) { Dust s2 = Dust.NewDustPerfect(imp, DustID.Shadowflame, Main.rand.NextVector2Circular(1.5f, 1.5f), 120, default, 1.1f); TimeStopWorldFx.Mark(s2); s2.noGravity = true; }
				}
				break;
		}
	}

	Color FinColor => Color.Lerp(Kit.AuraColor, Color.White, 0.35f);

	void FinisherChargeFx(float p)
	{
		if (Main.dedServ) return;
		Vector2 fist = Projectile.Center + AtkDir * 14f;
		int n = p < 0.5f ? 1 : 2;
		for (int i = 0; i < n; i++)
		{
			if (!Main.rand.NextBool(2)) continue;
			Vector2 from = fist + Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(40f, 70f);
			Vector2 v = (fist - from) * (0.07f + 0.08f * p);
			Dust d = Dust.NewDustPerfect(from, DustID.FireworksRGB, v, 0, FinColor, 0.6f + 0.6f * p); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (tickCount % 5 == 0) AddGhost(Projectile.Center + Main.rand.NextVector2Circular(4f, 3f), 0.25f + 0.25f * p);
	}

	void FinisherStrongFx()
	{
		if (Main.dedServ) return;
		if (Kit.Id == StandId.StarPlatinum) { SpStrongFx(); return; }
		if (Kit.Id == StandId.KingCrimson) { KcStrongFx(); return; }
		Vector2 dir = AtkDir;
		Vector2 imp = Projectile.Center + dir * 60f;
		bool frozen = TimeStopSystem.Frozen;
		for (int i = 0; i < 12; i++)
		{
			Vector2 v = (i / 12f * MathHelper.TwoPi).ToRotationVector2() * (frozen ? 0.5f : 4.5f);
			Dust d = Dust.NewDustPerfect(imp, DustID.FireworksRGB, v, 0, FinColor, 0.9f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 6; i++)
		{
			Dust d = Dust.NewDustPerfect(imp, Kit.Id == StandId.TheWorld ? DustID.GoldFlame : Kit.Id == StandId.KingCrimson ? DustID.CrimsonTorch : DustID.PurpleTorch,
				dir.RotatedByRandom(0.7f) * Main.rand.NextFloat(3f, 8f) * (frozen ? 0.1f : 1f), 0, default, 1.6f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 3; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(0f, 30f), Y = Main.rand.NextFloat(-16f, 16f), Len = Main.rand.NextFloat(60f, 100f), Life = 7, MaxLife = 7 });
		AddGhost(Projectile.Center - dir * 10f, 0.5f);
	}

	void FinisherHeavyFx()
	{
		if (Main.dedServ) return;
		if (Kit.Id == StandId.StarPlatinum) { SpHeavyFx(); return; }
		Vector2 dir = AtkDir;
		Vector2 imp = Projectile.Center + dir * 64f;
		bool frozen = TimeStopSystem.Frozen;
		float sp = frozen ? 0.12f : 1f;
		for (int ring = 0; ring < 2; ring++)
		{
			int n = ring == 0 ? 32 : 20;
			for (int i = 0; i < n; i++)
			{
				Vector2 v = (i / (float)n * MathHelper.TwoPi).ToRotationVector2() * (ring == 0 ? 9f : 5f) * sp;
				v.X *= ring == 0 ? 1f : 1.4f;
				Dust d = Dust.NewDustPerfect(imp, DustID.FireworksRGB, v, 0, ring == 0 ? FinColor : Color.White, ring == 0 ? 1.3f : 0.9f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		for (int i = 0; i < 18; i++)
		{
			int type = Kit.Id == StandId.TheWorld ? DustID.GoldFlame : Kit.Id == StandId.KingCrimson ? DustID.CrimsonTorch : (i % 3 == 0 ? DustID.YellowStarDust : DustID.PurpleTorch);
			Dust d = Dust.NewDustPerfect(imp, type, dir.RotatedByRandom(0.55f) * Main.rand.NextFloat(5f, 14f) * sp, 0, default, Main.rand.NextFloat(1.4f, 2.2f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 7; i++)
			streaks.Add(new Streak { X = Main.rand.NextFloat(10f, 50f), Y = Main.rand.NextFloat(-34f, 34f), Len = Main.rand.NextFloat(90f, 160f), Life = 11, MaxLife = 11 });
		AddGhost(Projectile.Center - dir * 8f, 0.7f);
		AddGhost(Projectile.Center - dir * 22f, 0.45f);
		float v2 = 0.32f * StandSounds.Regional(imp);
		if (v2 > 0.01f) SoundEngine.PlaySound(SoundID.Item14 with { Volume = v2, Pitch = -0.35f, MaxInstances = 3 }, imp);
	}

	void StanceGlint(bool big)
	{
		if (Main.dedServ) return;
		int n = big ? 16 : (tickCount % 6 == 0 ? 1 : 0);
		for (int i = 0; i < n; i++)
		{
			Vector2 v = big ? Main.rand.NextVector2CircularEdge(3f, 3f) : new Vector2(0f, -1f);
			Vector2 at = Projectile.Center + (big ? Vector2.Zero : new Vector2((facingRight ? -1f : 1f) * 8f, Main.rand.NextFloat(-30f, 10f)));
			Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, v, 0, Color.Lerp(Kit.AuraColor, Color.White, 0.6f), big ? 1f : 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void ParryClash()
	{
		if (Main.dedServ) return;
		Player owner = Main.player[Projectile.owner];
		for (int i = 0; i < 36; i++)
		{
			Vector2 dir = (i / 36f * MathHelper.TwoPi).ToRotationVector2();
			Dust d = Dust.NewDustPerfect(owner.Center + dir * 10f, DustID.FireworksRGB, dir * 6.5f, 0, Color.Lerp(Kit.AuraColor, Color.White, 0.7f), 1.15f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		for (int i = 0; i < 14; i++)
		{
			Dust d = Dust.NewDustPerfect(owner.Center + Main.rand.NextVector2Circular(16f, 22f), DustID.GoldCoin, Main.rand.NextVector2Circular(5f, 5f), 80, Color.White, 1.1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (Projectile.owner == Main.myPlayer)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(owner.Center, Main.rand.NextVector2Unit(), 5f, 12f, 12, 1500f, "TBARX_SCClash"));
	}

	void DashChargeFx(float p)
	{
		if (Main.dedServ) return;
		Vector2 tip = Projectile.Center + dashVec * 46f;
		int n = 1 + (int)(p * 2f);
		for (int i = 0; i < n; i++)
		{
			Vector2 dir = Main.rand.NextVector2Unit();
			float r = MathHelper.Lerp(70f, 40f, p) + Main.rand.NextFloat(14f);
			Dust d = Dust.NewDustPerfect(tip + dir * r, DustID.FireworksRGB, -dir * MathHelper.Lerp(2.5f, 5f, p), 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.5f)), MathHelper.Lerp(0.6f, 1.1f, p)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void SilverBurst(Vector2 at, int n, float speed)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < n; i++)
		{
			Dust d = Dust.NewDustPerfect(at + Main.rand.NextVector2Circular(10f, 18f), DustID.FireworksRGB, Main.rand.NextVector2Circular(speed, speed), 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.6f)), Main.rand.NextFloat(0.8f, 1.25f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void SilverTrail(Vector2 from, Vector2 to)
	{
		if (Main.dedServ) return;
		float len = Vector2.Distance(from, to);
		int n = Math.Clamp((int)(len / 12f), 2, 50);
		for (int i = 0; i <= n; i++)
		{
			Vector2 at = Vector2.Lerp(from, to, i / (float)n) + Main.rand.NextVector2Circular(4f, 12f);
			Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, Vector2.Zero, 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.7f)), Main.rand.NextFloat(0.6f, 1f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true; d.fadeIn = 1.1f;
		}
	}

	void AddGhost(Vector2 pos, float alpha)
	{
		if (Main.dedServ || anim.Sheet == null) return;
		ghosts.Add(new Ghost { Pos = pos, Sheet = anim.Sheet, Frame = anim.Frame, Right = facingRight, Alpha = alpha, Rot = drawRot });
		if (ghosts.Count > 24) ghosts.RemoveAt(0);
	}

	void AddGhostAs(Vector2 pos, Sheet sh, int frame, bool right, float rot, float alpha)
	{
		if (Main.dedServ || sh == null) return;
		ghosts.Add(new Ghost { Pos = pos, Sheet = sh, Frame = frame, Right = right, Alpha = alpha, Rot = rot });
		if (ghosts.Count > 24) ghosts.RemoveAt(0);
	}

	void ChariotFxTick()
	{
		if (sc != ScPhase.DashFinal && sc != ScPhase.DashPrep && !(Kit.DashFinisher && finStep >= 0)) drawRot = 0f;
		for (int i = ghosts.Count - 1; i >= 0; i--) { ghosts[i].Alpha -= 0.06f; if (ghosts[i].Alpha <= 0f) ghosts.RemoveAt(i); }
		if (lineTicks > 0) lineTicks--;
		if (shockT >= 0 && ++shockT > ShockTicks) shockT = -1;
		for (int i = wisps.Count - 1; i >= 0; i--) { wisps[i].T += wisps[i].Speed; if (wisps[i].T >= 1f) wisps.RemoveAt(i); }
		for (int i = streaks.Count - 1; i >= 0; i--) { streaks[i].Life--; streaks[i].X += 6f; if (streaks[i].Life <= 0) streaks.RemoveAt(i); }
	}

	void DrawSheetFrame(Sheet s, int frame, Vector2 pos, Color color, SpriteEffects fx, float rot = 0f)
	{
		Texture2D tex = Tex(s.Path);
		if (tex == null) return;
		int fh = tex.Height / s.Frames;
		Rectangle src = new(0, Math.Clamp(frame, 0, s.Frames - 1) * fh, tex.Width, fh);
		int f0 = Math.Clamp(frame, 0, s.Frames - 1);
		Vector2 off = new Vector2(s.OffXAt(f0) * (fx == SpriteEffects.FlipHorizontally ? -1f : 1f), s.OffYAt(f0)).RotatedBy(rot);
		Main.EntitySpriteDraw(tex, pos + off - Main.screenPosition, src, color, rot, new Vector2(tex.Width / 2f, fh / 2f), s.Scale, fx, 0);
	}

	void DrawChariotBehind()
	{
		foreach (var g in ghosts)
		{
			Color c = Kit.AuraColor * (g.Alpha * 0.6f); c.A = 0;
			DrawSheetFrame(g.Sheet, g.Frame, g.Pos, c, g.Right ? SpriteEffects.FlipHorizontally : SpriteEffects.None, g.Rot);
		}
		bool glow = (scRush || (cycle.Barrage && !Kit.Ranged && !Kit.Chariot)) && inCombat;
		if (glow)
		{
			float pulse = 0.5f + 0.5f * (float)Math.Sin(tickCount * 0.4f);
			Color cg = Color.Lerp(Kit.AuraColor, Color.White, 0.4f) * (0.35f + 0.2f * pulse); cg.A = 0;
			SpriteEffects fx = facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
			for (int i = 0; i < 6; i++)
				DrawFrame(Projectile.Center + new Vector2(3f + 2f * pulse, 0f).RotatedBy(MathHelper.TwoPi * i / 6f + tickCount * 0.1f), cg, fx);
			if (Kit.Chariot)
			{
				Color cw = Color.White * 0.28f; cw.A = 0;
				float back = facingRight ? -1f : 1f;
				for (int i = 1; i <= 3; i++)
					DrawFrame(Projectile.Center + new Vector2(back * (5f * i + 2f * pulse), Main.rand.NextFloat(-1.5f, 1.5f)), cw * (1f - 0.25f * i), fx);
			}
		}
	}

	void DrawStreaks()
	{
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		DrawShock();
		if (lineTicks > 0)
		{
			float a = lineTicks / (float)LineMax;
			Color glow = Kit.AuraColor * (0.45f * a); glow.A = 0;
			Color core = Color.White * (0.9f * a); core.A = 0;
			DrawSoftLine(lineFrom, lineTo, 14f + 26f * (1f - a), glow);
			DrawSoftLine(lineFrom, lineTo, 3f + 3f * a, core);
		}
		foreach (var w in wisps)
		{
			float e = 1f - (1f - w.T) * (1f - w.T) * (1f - w.T);
			float alpha = Math.Min(1f, w.T / 0.12f) * (1f - 0.55f * w.T) * Math.Min(1f, (1f - w.T) / 0.18f);
			Vector2 nrm = w.Dir.RotatedBy(MathHelper.PiOver2);
			Vector2 c = w.Base + nrm * (w.Side * w.Half * e);
			Vector2 half = w.Dir * (w.Len * (1f - 0.4f * w.T) * 0.5f);
			Color col = Color.Lerp(Kit.AuraColor, Color.White, 0.35f) * (0.55f * alpha); col.A = 0;
			DrawSoftLine(c - half, c + half, 6f, col);
		}
		if (streaks.Count == 0) return;
		Vector2 dv = !Kit.Chariot && sc == ScPhase.Off && cycle.Barrage && finStep < 0 && wp == WPhase.None ? rushDir : AtkDir;
		Vector2 nv = dv.RotatedBy(MathHelper.PiOver2);
		float thick = Kit.Chariot ? 1f : 1.8f;
		foreach (var s in streaks)
		{
			float a = s.Life / s.MaxLife;
			Vector2 start = Projectile.Center + dv * s.X + nv * s.Y;
			Vector2 end = start + dv * s.Len;
			Color glow = Kit.AuraColor * (0.55f * a); glow.A = 0;
			Color core = Color.White * a; core.A = 0;
			DrawSoftLine(start, end, 9f * thick, glow);
			DrawSoftLine(start, end, 2.5f * thick, core);
			Main.EntitySpriteDraw(px, end - Main.screenPosition, new Rectangle(0, 0, 1, 1), core, MathHelper.PiOver4, new Vector2(0.5f), new Vector2(5f * a, 5f * a), SpriteEffects.None, 0);
		}
	}
}
