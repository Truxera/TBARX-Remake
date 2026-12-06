using System;

namespace TBARX.Common;

public sealed class Sheet
{
	public readonly string Path;
	public readonly int Frames;
	public readonly float Tpf;
	public readonly bool Loop;
	public float OffX, OffY;
	public int HitFrame = -1;
	public float[] Durations;
	public bool Crossfade;
	public int First;
	public float Scale = 1f;
	public float[] FrameOffX, FrameOffY;
	public float OffXAt(int f) => OffX + (FrameOffX != null && f >= 0 && f < FrameOffX.Length ? FrameOffX[f] : 0f);
	public float OffYAt(int f) => OffY + (FrameOffY != null && f >= 0 && f < FrameOffY.Length ? FrameOffY[f] : 0f);

	public float FrameTicks(int frame) => Durations != null && frame >= 0 && frame < Durations.Length ? Durations[frame] : Tpf;

	public Sheet(string path, int frames, float ticksPerFrame, bool loop = false)
	{
		Path = path; Frames = frames; Tpf = ticksPerFrame; Loop = loop;
	}

	public int Ticks(int limit = -1)
	{
		int n = limit > 0 ? limit : Frames;
		if (Durations == null) return (int)Math.Ceiling(n * Tpf - 0.001);
		float sum = 0f;
		for (int i = 0; i < n; i++) sum += FrameTicks(i);
		return (int)Math.Ceiling(sum - 0.001);
	}
}

public sealed class Animator
{
	public Sheet Sheet;
	public int Frame;
	public bool Finished;
	public bool Reverse;
	public int Limit;
	float t;

	public int Count => Limit > 0 ? Limit : (Sheet?.Frames ?? 1);

	public void Play(Sheet s, bool reverse = false, int limit = -1)
	{
		Sheet = s; Reverse = reverse; Limit = limit;
		Frame = reverse ? Count - 1 : Math.Min(s?.First ?? 0, Count - 1); t = 0; Finished = false;
	}

	public void Hold(Sheet s, int frame)
	{
		Sheet = s; Reverse = false; Limit = -1; Frame = frame; t = 0; Finished = true;
	}

	public void Seek(int frame) { Frame = Math.Clamp(frame, 0, Count - 1); t = 0; Finished = false; }

	public bool Is(Sheet s, bool reverse = false, int limit = -1) => Sheet == s && Reverse == reverse && Limit == limit;

	public void Tick()
	{
		if (Sheet == null || (Finished && !Sheet.Loop)) return;
		t += 1f;
		while (t >= Sheet.FrameTicks(Frame))
		{
			t -= Sheet.FrameTicks(Frame);
			Advance();
			if (Finished) break;
		}
	}

	public float Progress => Sheet == null || Finished ? 0f : Math.Clamp(t / Math.Max(0.001f, Sheet.FrameTicks(Frame)), 0f, 1f);

	void Advance()
	{
		int n = Count;
		if (!Reverse)
		{
			if (Frame + 1 >= n) { if (Sheet.Loop) Frame = Sheet.First; else Finished = true; }
			else Frame++;
		}
		else
		{
			if (Frame - 1 < 0) { if (Sheet.Loop) Frame = n - 1; else Finished = true; }
			else Frame--;
		}
	}
}

public static class StandLevels
{
	public static bool Calamity;
	public static int MaxLevelValue = 17;
	public static int MaxLevel => MaxLevelValue;

	public static readonly float[] DpsVanilla = {
		10,
		12, 14, 16, 18, 21, 24, 27,
		40,
		50, 70, 78, 100, 120,
		135, 150, 165, 260 };
	public static readonly float[] DpsCalamity = {
		10,
		12, 14, 16, 18, 21, 24, 27, 30, 33, 37, 45,
		60,
		72, 82, 88, 96, 105, 115, 122, 128, 140, 165,
		185, 200, 220, 228, 245, 260, 275, 290, 305, 330, 345, 420,
		520, 570, 700, 730, 820, 880, 940, 1100, 1150, 1280,
		1550, 2100, 2200, 2800, 3400 };

	public const int PunchTicks = 15;
	public const float PunchHitsPerSec = 60f / PunchTicks;
	public const float BarrageHitsPerSec = 10f, BarrageDpsMultiplier = 1.25f;
	public static float PunchHit(int level, float mult) => Dps(level) * mult / PunchHitsPerSec;
	public static float BarrageHit(int level, float mult, float rushMult = BarrageDpsMultiplier) => Dps(level) * mult * rushMult / BarrageHitsPerSec;

	public const float MinRangeTiles = 12f;
	public const float MinTimeStopSeconds = 1f;

	public static int ArmorPen(int level)
	{
		float t = Clamp(level) / (float)Math.Max(1, MaxLevel);
		float max = Calamity ? 60f : 30f;
		return (int)Math.Round(3f + (max - 3f) * (float)Math.Pow(t, 1.2));
	}
	public static int Clamp(int level) => Math.Max(0, Math.Min(MaxLevel, level));
	public const int SkillMaxLevel = 17;
	public static float Frac(int level) => Math.Min(Clamp(level), SkillMaxLevel) / (float)SkillMaxLevel;
	public static float EaseFrac(int level) { float t = Frac(level); return 1f - (1f - t) * (1f - t); }
	public static float LerpEase(float atMin, float atMax, int level) => atMin + (atMax - atMin) * EaseFrac(level);
	public static float Lerp(float atMin, float atMax, int level) => atMin + (atMax - atMin) * Frac(level);
	public static float Dps(int level) { var t = Calamity ? DpsCalamity : DpsVanilla; return t[Math.Min(Clamp(level), t.Length - 1)]; }
	public static float RangeTiles(int level, float maxTiles, float minTiles = MinRangeTiles) => Lerp(minTiles, maxTiles, level);

	public static int ShardCount(int level) => 1 + (int)Math.Floor(4f * EaseFrac(level) + 0.1f);
	public static float SharpSeconds(int level) => Lerp(5f, 10f, level);
	public static float SharpCooldown(int level) => Lerp(60f, 40f, level);
	public static float SplashCooldown(int level) => Lerp(120f, 60f, level);
	public const float SplashSeconds = 20f;
	public static int WebRings(int level) => 2 + (int)Math.Round(4f * Frac(level));
	public static int WebSpokes(int level) => 8 + 2 * (int)Math.Round(4f * Frac(level));
	public static float WebRadiusTiles(int level) => Lerp(14f, 40f, level);
	public static int WebSegments(int level)
	{
		int r = WebRings(level), s = WebSpokes(level), n = r * s * 2;
		if (level >= 7) n += (r - 1) * (s / 2);
		if (level >= SkillMaxLevel) n += (r - 1) * (s / 2) + s;
		return n;
	}
	public static float SharpMult(int level) => level >= SkillMaxLevel ? 2f : level >= 7 ? 1.5f : 1f;
	public static float TimeStopSeconds(int level, float maxSeconds) => LerpEase(MinTimeStopSeconds, maxSeconds, level);
	public static int BlockArmor(int level) => (int)Math.Round(6 + ((Calamity ? 140 : 75) - 6) * Clamp(level) / (float)Math.Max(1, MaxLevel));

	public static float TimeStopCooldown(int level) => Lerp(180f, 90f, level);
	public static float BlockCooldownFor(int level) => Lerp(60f, 40f, level);
	public static float BlockSeconds(int level) => Lerp(5f, 10f, level);
	public static float TeleportCooldown(int level) => Lerp(40f, 20f, level);
	public static float TimeSkipCooldown(int level) => Lerp(120f, 60f, level);
	public static float TimeSkipSeconds(int level) => LerpEase(5f, 10f, level);
	public static float ReachEase(int level) { float t = Frac(level); return 1f - (1f - t) * (1f - t) * (1f - t); }
	public const float SkillReachMaxTiles = 60f;
	public static float TeleportReachTiles(int level) => 17.5f + (SkillReachMaxTiles - 17.5f) * ReachEase(level);
	public const int KnivesPerRing = 15;
	public const float KnifeFanSpread = MathF.PI / 3f;
	public const float KnifeTurnRate = 0.03f;
	public static int KnifeRings(int level) => 1 + (level >= 6 ? 1 : 0) + (level >= 12 ? 1 : 0) + (level >= 15 ? 1 : 0);
	public static float CutCooldown(int level) => Lerp(60f, 30f, level);
	public const float CutDamageMult = 15f;
	public static float EpitaphCooldown(int level) => Lerp(60f, 30f, level);
	public const float EpitaphMinHitPct = 0.05f;
	public static float ToughDR(int level) => Lerp(0.10f, 0.25f, level);
	public static float SpPrecisionCrit(int level) => Lerp(5f, 15f, level);
	public static float UndyingBloodPct(int level) => Lerp(0.15f, 0.35f, level);
	public const int UndyingBloodTicks = 300;
	public const float BlockCounterMult = 2f;
	public static readonly float[] UndyingBloodWeights = { 0.05f, 0.10f, 0.15f, 0.20f, 0.50f };
	public static float UndyingBloodCum(int sec) { float c = 0f; for (int i = 0; i < sec && i < UndyingBloodWeights.Length; i++) c += UndyingBloodWeights[i]; return c; }
	public static float HgFlightTimeBoost(int level) => Lerp(0.25f, 0.50f, level);
	public static float HgWingSpeedBoost(int level) => Lerp(0.10f, 0.20f, level);

	public const int ChariotRushPeriod = 10;
	public const float ParrySeconds = 3f;
	public const int ParryImmuneTicks = 60;
	public const float ParryHitMult = 5f;
	public static float ParryCooldown(int level) => Lerp(60f, 20f, level);
	public const float ChariotDashMult = 30f;
	public const float ChariotShockMult = 0.75f;
	public const float ChariotShockKnockback = 16f;
	public static float ChariotShockRadius(int level) => Lerp(80f, 144f, level);
	public const float ChariotDashRangeMult = 2f;
	public static float ChariotDashCooldown(int level) => Lerp(120f, 60f, level);
	public static float ChariotSpeed(int level) => Lerp(0.10f, 0.20f, level);
	public static float ChariotAccel(int level) => Lerp(0.25f, 0.50f, level);
	public static readonly float[] ChariotFinRepeatMult = { 1f, 0.75f, 0.5f, 0.5f };
	public static int ChariotFinDashes(int level) => 1 + (level >= 6 ? 1 : 0) + (level >= 12 ? 1 : 0) + (level >= 15 ? 1 : 0);
	public static float ChariotFinDashLen(int level) => Lerp(256f, 480f, level);
	public static float ChariotFinDashHalf(int level) => Lerp(34f, 46f, level);

	public const int MagiThrowTicks = 28;
	public const float MagiFalconMult = 4f;
	public static float MagiBlastTiles(int level) => Lerp(2.75f, 6f, level);
	public static float MagiFalconBlastTiles(int level) => Lerp(5f, 10f, level);
	public const float MagiBurnPct = 0.20f;
	public const int MagiBurnTicks = 180;
	public static float MagiFlameSeconds(int level) => Lerp(5f, 10f, level);
	public static int MagiBreathCount(int level) => level >= SkillMaxLevel ? 3 : level >= 7 ? 2 : 1;
	public const int MagiBreathPeriod = 5;
	public const float MagiBreathDps = 1.6f;
	public static float MagiBreathBlastTiles(int level) => Lerp(1.75f, 3.5f, level);
	public const float MagiCrossMult = 20f;
	public const int MagiCrossChargeTicks = 180;
	public const float MagiCrossSeconds = 5f;
	public const float MagiFieldMult = 1f;
	public static float MagiCrossScale(int level) => Lerp(3.75f, 6.875f, level);
	public static float MagiCrossCooldown(int level) => Lerp(180f, 90f, level);

	public static bool TestCooldowns;
	public static float Cooldown(float seconds) => TestCooldowns ? Math.Min(seconds, 5f) : seconds;

	public static int Ticks(float seconds) => (int)Math.Round(seconds * 60f);

	public static int Level(bool[] checks)
	{
		int n = 0;
		foreach (bool c in checks) if (c) n++;
		return Clamp(n);
	}
}

public sealed class AttackCycle
{
	public const int PunchesPerCycle = 6;
	public int PunchPeriod = 15;
	public int HitTick = 5;
	public int BarrageInterval = 6;
	public int BarrageDelay = 4;

	public bool Barrage;
	public int PunchesDone;
	public bool RightHand;
	public bool InPunch;
	public int PunchTimer;
	public int BarrageTimer;

	public bool EvStartPunch, EvHit, EvStartBarrage, EvEnded;

	public void Reset()
	{
		Barrage = false; PunchesDone = 0; RightHand = false; InPunch = false; PunchTimer = 0; BarrageTimer = 0;
	}

	public void Tick(bool hasTarget)
	{
		EvStartPunch = EvHit = EvStartBarrage = EvEnded = false;
		if (!Barrage)
		{
			if (!InPunch)
			{
				if (!hasTarget) { Reset(); EvEnded = true; return; }
				InPunch = true; PunchTimer = 0; EvStartPunch = true;
			}
			else PunchTimer++;

			if (InPunch && PunchTimer == HitTick) EvHit = true;

			if (InPunch && PunchTimer >= PunchPeriod - 1)
			{
				InPunch = false; PunchesDone++; RightHand = !RightHand;
				if (PunchesDone >= PunchesPerCycle) { Barrage = true; BarrageTimer = -1; EvStartBarrage = true; }
				else if (!hasTarget) { Reset(); EvEnded = true; }
			}
		}
		else
		{
			if (!hasTarget) { Reset(); EvEnded = true; return; }
			BarrageTimer++;
			if (BarrageTimer >= BarrageDelay && (BarrageTimer - BarrageDelay) % BarrageInterval == 0) EvHit = true;
		}
	}
}

public enum TsPhase { Ready, Charge, Warmup, Hold, Cast, Return, Active }

public sealed class TimeStopSequencer
{
	public TsPhase Phase;
	public int Timer;
	public int ChargeTicks, WarmupTicks = 180, CastTicks, ReturnTicks, ActiveTicks;
	bool queuedRelease;
	public bool Released => queuedRelease;

	public bool EvFreezeBegin, EvReturnBegin, EvCountdownBegin, EvFreezeEnd, EvAborted, EvWarmupDone;

	public bool Busy => Phase == TsPhase.Charge || Phase == TsPhase.Warmup || Phase == TsPhase.Hold || Phase == TsPhase.Cast || Phase == TsPhase.Return;
	public float WarmupProgress => Phase == TsPhase.Warmup ? Timer / (float)System.Math.Max(1, WarmupTicks) : Phase == TsPhase.Hold || Phase == TsPhase.Cast ? 1f : 0f;
	public bool Freezing => Phase == TsPhase.Cast || Phase == TsPhase.Return || Phase == TsPhase.Active;

	public bool TryStart(int activeTicks)
	{
		if (Phase != TsPhase.Ready) return false;
		ActiveTicks = activeTicks; Phase = TsPhase.Charge; Timer = 0; queuedRelease = false; Joined = false;
		return true;
	}

	public void Tick(bool held)
	{
		EvFreezeBegin = EvReturnBegin = EvCountdownBegin = EvFreezeEnd = EvAborted = EvWarmupDone = false;
		switch (Phase)
		{
			case TsPhase.Charge:
				Timer++;
				queuedRelease = !held;
				if (Timer >= ChargeTicks) { Phase = TsPhase.Warmup; Timer = 0; }
				break;
			case TsPhase.Warmup:
				Timer++;
				queuedRelease = !held;
				if (Timer >= WarmupTicks)
				{
					EvWarmupDone = true;
					if (queuedRelease) EnterCast();
					else { Phase = TsPhase.Hold; Timer = 0; }
				}
				break;
			case TsPhase.Hold:
				if (!held) EnterCast();
				break;
			case TsPhase.Cast:
				Timer++;
				if (Timer >= CastTicks) { Phase = TsPhase.Return; Timer = 0; EvReturnBegin = true; }
				break;
			case TsPhase.Return:
				Timer++;
				if (Timer >= ReturnTicks) { Phase = TsPhase.Active; Timer = 0; EvCountdownBegin = true; }
				break;
			case TsPhase.Active:
				Timer++;
				if (Timer >= ActiveTicks) { Phase = TsPhase.Ready; Timer = 0; EvFreezeEnd = true; }
				break;
		}
	}

	void EnterCast() { Phase = TsPhase.Cast; Timer = 0; EvFreezeBegin = true; }

	public bool Joined;
	public bool StartJoined(int activeTicks)
	{
		if (Phase != TsPhase.Ready) return false;
		ActiveTicks = activeTicks; Phase = TsPhase.Active; Timer = 0; Joined = true;
		return true;
	}

	public void Cancel()
	{
		if (Phase == TsPhase.Ready) return;
		bool was = Freezing;
		Phase = TsPhase.Ready; Timer = 0;
		if (was) EvFreezeEnd = true; else EvAborted = true;
	}
}

public enum BlockPhase { Off, In, On, Out }

public sealed class BlockToggle
{
	public BlockPhase Phase;
	public int Timer, InTicks, OutTicks;
	bool queued;

	public bool ArmorActive => Phase == BlockPhase.In || Phase == BlockPhase.On;
	public void SkipIn() { if (Phase == BlockPhase.In) Timer = InTicks; }

	public void Toggle()
	{
		switch (Phase)
		{
			case BlockPhase.Off: Phase = BlockPhase.In; Timer = 0; break;
			case BlockPhase.On: Phase = BlockPhase.Out; Timer = 0; break;
			default: queued = !queued; break;
		}
	}

	public void Tick()
	{
		switch (Phase)
		{
			case BlockPhase.In:
				Timer++;
				if (Timer >= InTicks)
				{
					if (queued) { queued = false; Phase = BlockPhase.Out; Timer = 0; }
					else { Phase = BlockPhase.On; Timer = 0; }
				}
				break;
			case BlockPhase.Out:
				Timer++;
				if (Timer >= OutTicks)
				{
					if (queued) { queued = false; Phase = BlockPhase.In; Timer = 0; }
					else { Phase = BlockPhase.Off; Timer = 0; }
				}
				break;
		}
	}

	public void ForceOff() { Phase = BlockPhase.Off; Timer = 0; queued = false; }
}

public enum TpPhase { Ready, Fade, Appear }

public sealed class TeleportSequencer
{
	public TpPhase Phase;
	public int Timer, FadeTicks, AppearTicks;
	public bool EvTeleport, EvDone;

	public bool Busy => Phase != TpPhase.Ready;

	public bool TryStart()
	{
		if (Phase != TpPhase.Ready) return false;
		Phase = TpPhase.Fade; Timer = 0; return true;
	}

	public void Tick()
	{
		EvTeleport = EvDone = false;
		switch (Phase)
		{
			case TpPhase.Fade:
				Timer++;
				if (Timer >= FadeTicks) { Phase = TpPhase.Appear; Timer = 0; EvTeleport = true; }
				break;
			case TpPhase.Appear:
				Timer++;
				if (Timer >= AppearTicks) { Phase = TpPhase.Ready; Timer = 0; EvDone = true; }
				break;
		}
	}

	public void Cancel() { Phase = TpPhase.Ready; Timer = 0; }
}
