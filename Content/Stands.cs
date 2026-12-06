using Microsoft.Xna.Framework;
using TBARX.Common;

namespace TBARX.Content;

public class StarPlatinumStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/StarPlatinum/";
	const string S = "TBARX/Assets/Sounds/StarPlatinum/";
	static readonly StandKit kit = new()
	{
		Id = StandId.StarPlatinum,
		PlaceholderTexture = A + "SPIdle",
		DamageMult = 1.2f,
		RushDpsMult = 1.5f,
		MaxRangeTiles = 35f,
		MaxTsSeconds = 5f,
		PunchHitFrame = 1,
		GlideSpawn = true,
		IdleBack = 22,
		FadeSpawn = true,
		AuraColor = new Color(255, 0, 255),
		VolSpawn = 0.76f, VolSignal = 0.95f, VolRestore = 0.32f,
		Tint = new Color(170, 110, 255),
		Spawn = new Sheet(A + "SPSummon", 10, 4f),
		Despawn = new Sheet(A + "SPDespawn", 6, 5f),
		Idle = new Sheet(A + "SPIdle", 14, 4f, true),
		PunchA = new Sheet(A + "SPPunchL", 3, StandLevels.PunchTicks / 3f),
		PunchB = new Sheet(A + "SPPunchR", 3, StandLevels.PunchTicks / 3f),
		Directional = true,
		PunchUA = new Sheet(A + "SPPunch_Up_LeftHand", 3, StandLevels.PunchTicks / 3f),
		PunchUB = new Sheet(A + "SPPunch_Up_RightHand", 3, StandLevels.PunchTicks / 3f),
		PunchDA = new Sheet(A + "SPPunch_Down_LeftHand", 3, StandLevels.PunchTicks / 3f),
		PunchDB = new Sheet(A + "SPPunch_Down_RightHand", 3, StandLevels.PunchTicks / 3f),
		FinisherAfterTicks = 180,
		Finisher = new[]
		{
			new FinisherStep(new Sheet(A + "SPPunchStrong_Middle_LeftHand", 12, 2.4f) { OffX = -4f }, 2, 1f, 4.5f) { Limit = 11 },
			new FinisherStep(new Sheet(A + "SPPunchStrong_UpDown_RightHand", 12, 2.4f) { OffX = -5f }, 3, 1f, 5f) { Limit = 11 },
			new FinisherStep(new Sheet(A + "SPPunchStrong_UpDown_LeftHand", 12, 2.4f) { OffX = -5f, OffY = 1f }, 3, 1f, 8f),
			new FinisherStep(new Sheet(A + "SPDonutTransitionEnding", 13, 3f) { OffX = -2f }) { Charge = true },
			new FinisherStep(new Sheet(A + "SPDonutPunchEnding", 15, 3f), 6, 4f, 16f) { Heavy = true },
			new FinisherStep(new Sheet(A + "SPDonutRetractEnding", 8, 3f)),
		},
		BlockCounter = new[]
		{
			new FinisherStep(new Sheet(A + "SPPunchStrong_Middle_LeftHand", 12, 1.9f) { OffX = -4f }, 2, 1f, 4.5f) { Limit = 11 },
			new FinisherStep(new Sheet(A + "SPPunchStrong_UpDown_RightHand", 12, 1.9f) { OffX = -5f }, 3, 1f, 5f) { Limit = 11 },
			new FinisherStep(new Sheet(A + "SPPunchStrong_UpDown_LeftHand", 12, 1.9f) { OffX = -5f, OffY = 1f }, 3, 1f, 8f),
		},
		RushM = new Sheet(A + "SPRush_Middle", 4, 3f, true),
		RushU = new Sheet(A + "SPRush_Up", 4, 3f, true),
		RushD = new Sheet(A + "SPRush_Down", 4, 3f, true),
		PoseTrans = new Sheet(A + "SPPose_Transition", 15, 3f),
		PoseIdle = new Sheet(A + "SPPose_Idle", 11, 5f, true),
		BlockTrans = new Sheet(A + "SPBlockTransition", 11, 4f),
		BlockIdle = new Sheet(A + "SPBlockIdle", 7, 5f, true),
		FistFront = A + "StarFist",
		FistBack = A + "StarFistBack",
		SndSpawn = S + "SP_Spawn",
		SndDespawn = S + "SP_Spawn",
		DespawnSoundTick = 0,
		VolDespawn = 0.76f,
		SndTsSignal = S + "SP_TimeStopSignal",
		SndTsRestore = S + "SP_TimeRestore",
		RestoreTicks = 104,
		SndTick = S + "ClockStarTicking",
		CastTicks = 128,
		HasBlock = true,
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;
}

public class TheWorldStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/TheWorld/";
	const string S = "TBARX/Assets/Sounds/TheWorld/";
	static readonly StandKit kit = new()
	{
		Id = StandId.TheWorld,
		PlaceholderTexture = A + "TheWorldIdle",
		DamageMult = 1.0f,
		MaxRangeTiles = 30f,
		MaxTsSeconds = 9f,
		RushDpsMult = 1.5f,
		PunchHitFrame = 5,
		AuraColor = new Color(255, 215, 60),
		SpawnBackExtra = 44f,
		SndDespawn = S + "TheWorld_Spawn",
		DespawnSoundTick = 23,
		VolSpawn = 1f, VolDespawn = 1f, VolTeleport = 1f, VolSignal = 0.34f, VolRestore = 0.38f,
		Tint = new Color(255, 215, 80),
		Spawn = new Sheet(A + "Spawn", 22, 2.5f) { OffX = -11f, OffY = 5f },
		Despawn = new Sheet(A + "Despawn", 21, 2.5f) { OffX = -11f, OffY = 5f },
		Idle = new Sheet(A + "TheWorldIdle", 8, 6f, true),
		PunchA = new Sheet(A + "TheWorldPunchMiddle", 7, StandLevels.PunchTicks / 7f) { OffX = -10f, OffY = 7f, HitFrame = 5 },
		PunchB = new Sheet(A + "TheWorldPunchMiddleAlt", 8, StandLevels.PunchTicks / 8f) { OffX = -7f, OffY = 6f, HitFrame = 5 },
		Directional = true,
		PunchUA = new Sheet(A + "UpStartPunchWorld", 8, StandLevels.PunchTicks / 8f) { OffX = -10f, OffY = 12f, HitFrame = 4 },
		PunchUB = new Sheet(A + "UpStartPunchWorldTWO", 8, StandLevels.PunchTicks / 8f) { OffX = -7f, OffY = 6f, HitFrame = 4 },
		PunchDA = new Sheet(A + "DownStartPunch", 7, StandLevels.PunchTicks / 7f) { OffX = -6f, OffY = 3f, HitFrame = 4 },
		PunchDB = new Sheet(A + "DownStartPunchTWO", 8, StandLevels.PunchTicks / 8f) { OffX = -7f, OffY = 12f, HitFrame = 5 },
		RushM = new Sheet(A + "TheWorldRushMiddle", 4, 3f, true) { OffX = -3f, OffY = 5f },
		RushU = new Sheet(A + "TheWorldRushUp", 4, 3f, true) { OffX = -3f, OffY = 5f },
		RushD = new Sheet(A + "TheWorldRushDown", 4, 3f, true) { OffX = -1f, OffY = 2f },
		FinisherAfterTicks = 180,
		WeaponFinisher = true,
		WeaponGet = new Sheet(A + "Stop_GetTeleport", 31, 2f) { OffX = 29f, OffY = 20f, Durations = WorldGetDurations() },
		WeaponGetSnd1 = 7, WeaponGetSnd2 = 18,
		WeaponIdle = new Sheet(A + "Stop_Idle", 8, 6f, true) { OffX = 27f, OffY = 20f },
		WeaponDespawn = new Sheet(A + "TWWeaponDespawn", 13, 2.5f) { OffX = 29f, OffY = 20f },
		WeaponDespawnSoundTick = 25,
		Finisher = new[]
		{
			new FinisherStep(new Sheet(A + "Stop_Attack1", 9, 3f) { OffX = -31f, OffY = 16f }, 5, 1f, 5f) { Box = new[] { -30f, 140f, -40f, 45f }, Gap = 60f },
			new FinisherStep(new Sheet(A + "Stop_Attack2", 10, 3f) { OffX = -38f, OffY = -3f }, 5, 1.25f, 8f) { Box = new[] { -60f, 150f, -62f, 66f }, Gap = 60f },
			new FinisherStep(new Sheet(A + "Stop_Attack3", 11, 3f) { OffX = -8f, OffY = -23f, Durations = new[] { 3f, 3f, 10f, 12f, 14f, 3f, 3f, 4f, 4f, 4f, 4f } }, 5, 2.75f, 16f)
				{ Heavy = true, ChargeFrom = 2, BreakFrame = 7, Box = new[] { -10f, 100f, -80f, 62f }, Gap = 46f },
		},
		PoseTrans = new Sheet(A + "TheWorldIntoPose", 9, 3f),
		PoseBack = new Sheet(A + "TheWorldIntoPose", 9, 2f),
		PoseIdle = new Sheet(A + "TheWorldPoseIdle", 8, 6f, true),
		KnifeThrow = new Sheet(A + "TheWorldKnifeThrow", 14, 3f),
		FistFront = A + "TWRush",
		FistBack = A + "TWRushBack",
		SndSpawn = S + "TheWorld_Spawn",
		SndTeleport = S + "TheWorld_Spawn",
		SndTsSignal = S + "TheWorld_ZaWarudoSFX",
		SndTsRestore = S + "TheWorld_ZaWarudoReleaseSFX",
		RestoreTicks = 124,
		SndTick = S + "ClockTheWorldTicking",
		CastTicks = 135,
		HasTeleport = true,
		ThrowsKnives = true,
		KnifeThrowTick = 30,
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;

	static float[] WorldGetDurations()
	{
		var d = new float[31];
		for (int i = 0; i < 31; i++) d[i] = i >= 8 && i <= 17 ? 1f : 2f;
		return d;
	}
}

public class KingCrimsonStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/KingCrimson/";
	const string S = "TBARX/Assets/Sounds/KingCrimson/";
	static readonly StandKit kit = new()
	{
		Id = StandId.KingCrimson,
		PlaceholderTexture = A + "KCIdle",
		DamageMult = 1.0f,
		MaxRangeTiles = 25f,
		PunchHitFrame = 2,
		GlideSpawn = true,
		FadeSpawn = true,
		IdleBack = 24,
		AuraColor = new Color(235, 30, 70),
		Tint = new Color(225, 40, 80),
		Spawn = new Sheet(A + "KCSpawn", 7, 4f),
		Despawn = new Sheet(A + "KCDespawn", 7, 4f),
		Idle = new Sheet(A + "KCIdle", 5, 6f, true),
		PunchA = new Sheet(A + "KCPunchLeft", 4, StandLevels.PunchTicks / 4f) { OffX = -7f, OffY = -4f },
		PunchB = new Sheet(A + "KCPunchRight", 4, StandLevels.PunchTicks / 4f) { OffX = -7f, OffY = -2f },
		Directional = true,
		PunchUA = new Sheet(A + "KCPunchLeftUp", 4, StandLevels.PunchTicks / 4f) { OffX = -4f, OffY = -2f },
		PunchUB = new Sheet(A + "KCPunchRightUp", 4, StandLevels.PunchTicks / 4f) { OffX = -7f, OffY = -2f },
		PunchDA = new Sheet(A + "KCPunchLeftDown", 4, StandLevels.PunchTicks / 4f) { OffX = -7f, OffY = -4f },
		PunchDB = new Sheet(A + "KCPunchRightDown", 4, StandLevels.PunchTicks / 4f) { OffX = -7f, OffY = -2f },
		FinisherAfterTicks = 180,
		FinisherDpsMult = 1.4f,
		Finisher = new[]
		{
			new FinisherStep(new Sheet(A + "KC_Combo3_TimeErase", 12, 2.5f) { OffX = -7f, OffY = -2f }, 5, 1f, 4.5f) { Limit = 9, Erase = true },
			new FinisherStep(new Sheet(A + "KC_Combo3_TimeErase_Right", 12, 2.5f) { OffX = -7f, OffY = -2f }, 5, 1f, 8f) { Limit = 9, Erase = true },
			new FinisherStep(new Sheet(A + "KCDonutPrep", 15, 3f) { OffX = -10f }) { Charge = true },
			new FinisherStep(new Sheet(A + "KCDonutCommit", 6, 3f) { OffX = -1f, OffY = -6f }, 2, 4.5f, 0f) { Impale = true, Heavy = true },
			new FinisherStep(new Sheet(A + "KCDonutUndo", 12, 3f) { OffX = 5f, OffY = -4f }, 6, 1.5f, 16f) { ImpaleEnd = true, Heavy = true },
		},
		RushM = new Sheet(A + "KCRush", 4, 3f, true),
		RushU = new Sheet(A + "KCRushUp", 4, 3f, true),
		RushD = new Sheet(A + "KCRushDown", 4, 3f, true),
		FistFront = A + "KCFistFront",
		FistBack = A + "KCFistBack",
		SndSpawn = S + "KingSpawn",
		VolSpawn = 1f,
		HasCut = true,
		CutStart = new Sheet(A + "KCCutStart", 20, 4f) { OffY = -5f },
		CutIdle = new Sheet(A + "KCCutIdle", 5, 6f, true),
		CutAttack = new Sheet(A + "KCCutAttack", 13, 2.5f) { OffY = -5f },
		CutHitFrame = 3,
		SndCut = S + "BigTimeSkipTeleport",
		VolCut = 1f,
		HasTimeSkip = true,
		BigSkip = new Sheet(A + "KCBigSkip", 11, 5.5f),
		SndSkip = S + "KingFullEraseTime",
		VolSkip = 1f,
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;
}

public class HierophantGreenStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/HierophantGreen/";
	const string S = "TBARX/Assets/Sounds/HierophantGreen/";
	static readonly StandKit kit = new()
	{
		Id = StandId.HierophantGreen,
		PlaceholderTexture = A + "HGIdle",
		Ranged = true,
		DamageMult = 0.75f,
		AutoMult = 0.9f,
		AccuracyComp = 1.0f,
		RushDpsMult = 2.25f,
		MinRangeTiles = 24f,
		MaxRangeTiles = 60f,
		IdleBack = 26,
		AuraColor = new Color(60, 230, 120),
		Tint = new Color(90, 255, 150),
		Idle = new Sheet(A + "HGIdle", 6, 6f, true),
		Spawn = new Sheet(A + "HGSpawn", 16, 3f) { OffX = 6f, Crossfade = true,
			Durations = new float[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 4, 7, 7, 8, 8, 7, 5 } },
		Despawn = new Sheet(A + "HGDespawn", 6, 4f),
		ShootLD = new Sheet(A + "HGShootLeftDown", 8, 2.25f) { OffX = 5f, HitFrame = 5 },
		ShootLF = new Sheet(A + "HGShootLeftForward", 10, 1.8f) { OffX = 3f, HitFrame = 6 },
		ShootLU = new Sheet(A + "HGShootLeftUp", 8, 2.25f) { OffX = -9f, HitFrame = 5 },
		ShootRD = new Sheet(A + "HGShootRightDown", 9, 2f) { OffX = -9f, HitFrame = 6 },
		ShootRF = new Sheet(A + "HGShootRightForward", 9, 2f) { OffX = -9f, HitFrame = 5 },
		ShootRU = new Sheet(A + "HGShootRightUp", 8, 2.25f) { OffX = -9f, HitFrame = 5 },
		RushU = new Sheet(A + "HGRushUp", 6, 6f, true) { OffX = -4f, OffY = -5f },
		RushD = new Sheet(A + "HGRushDown", 6, 6f, true) { OffX = -4f, OffY = -5f },
		RushM = new Sheet(A + "HGRushDown", 6, 6f, true) { OffX = -4f, OffY = -5f },
		BuffInto = new Sheet(A + "HGIntoPose", 5, 4f) { OffX = 6f, OffY = -2f },
		BuffPose = new Sheet(A + "HGPose", 7, 3f) { OffX = 6f, OffY = -2f },
		SndBuff = S + "HGSharpSplash",
		SplashInto = new Sheet(A + "HGInto20m", 8, 2.5f) { OffX = 6f, OffY = -6f },
		SplashEnd = new Sheet(A + "HGSplashEnd", 6, 5f) { OffX = 3.5f, OffY = -3f },
		SndSplash = S + "HG20MSplash",
		SndSpawn = S + "HGSpawn",
		VolSpawn = 1f,
		FistFront = A + "EmeraldShard",
		FistBack = A + "EmeraldShard",
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;
}

public class SilverChariotStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/SilverChariot/";
	const string S = "TBARX/Assets/Sounds/SilverChariot/";
	static Sheet Thrust(string n, int frames, float ticks, float ox, float oy) => new(A + n, frames, ticks / frames) { OffX = ox, OffY = oy };
	static readonly StandKit kit = new()
	{
		Id = StandId.SilverChariot,
		PlaceholderTexture = A + "SCIdle",
		DamageMult = 1.0f,
		MaxRangeTiles = 30f,
		AuraColor = new Color(185, 205, 255),
		Tint = new Color(225, 235, 255),
		SpawnBackExtra = 44f,
		IdleBack = 26,
		Chariot = true,
		RushDpsMult = 1.5f,
		CombatGap = 58f,
		Idle = new Sheet(A + "SCIdle", 9, 6f, true),
		Spawn = new Sheet(A + "SCSpawn", 18, 4f) { OffX = 24f },
		Despawn = new Sheet(A + "SCDespawn", 9, 4f),
		Thrusts = new[] { Thrust("SCAttack1", 7, 15f, -7f, 6f), Thrust("SCAttack2", 9, 15f, -31f, 6f), Thrust("SCAttack3", 8, 15f, -24f, -4f) },
		ThrustsRush = new[] { Thrust("SCAttack1", 7, StandLevels.ChariotRushPeriod, -7f, 6f), Thrust("SCAttack2", 9, StandLevels.ChariotRushPeriod, -31f, 6f), Thrust("SCAttack3", 8, StandLevels.ChariotRushPeriod, -24f, -4f) },
		ThrustHit = new[] { 3, 4, 6 },
		FinisherAfterTicks = 180,
		DashFinisher = true,
		FinisherDpsMult = 1.1f,
		Finisher = new[]
		{
			new FinisherStep(new Sheet(A + "SilverFinisher_Afterimages", 11, 3f)
			{
				Durations = new float[] { 6, 6, 8, 2, 2, 2, 6, 6, 10, 5, 7 },
				FrameOffX = new float[] { -46, -46, -46, -46, -4, -4, -4, -4, -4, -22, -46 },
				FrameOffY = new float[] { 4, 4, 4, 4, -6, -6, -6, -6, -6, -1, 4 },
			}, 8, 1f, 0.3f),
		},
		Counter = new Sheet(A + "SCCounter", 6, 4f),
		CounterLoop = new Sheet(A + "SCCounter", 6, 6f, true) { First = 3 },
		Circle = new Sheet(A + "SCCircle", 12, 2f) { OffX = -38f, Durations = new float[] { 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 4 } },
		CircleHits = new[] { 7, 8, 9 },
		CircleTeleportFrame = 6,
		DashPrep = new Sheet(A + "SCDashPrep", 18, 5.5f) { OffX = -24f, OffY = 4f },
		DashHold = new Sheet(A + "SCDashPrep", 18, 5f, true) { OffX = -24f, OffY = 4f, First = 13 },
		DashFinal = new Sheet(A + "SCDashFinal", 13, 6f) { OffX = -46f, OffY = 4f, Durations = new float[] { 3, 3, 3, 3, 3, 6, 6, 6, 6, 6, 6, 6, 8 } },
		DashMoveFrame = 5,
		DashHitFrame = 12,
		SndSpawn = S + "SilverSummon",
		VolSpawn = 0.9f, VolParry = 0.63f, VolParryHit = 0.5f, VolDashInto = 0.5f, VolDashFinal = 0.45f,
		SndParry = S + "ParryStance",
		SndParryHit = S + "ParryHit",
		SndDashInto = S + "SilverDashInto",
		SndDashFinal = S + "SilverDashFinal",
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;
}

public class MagiciansRedStand : StandMinion
{
	const string A = "TBARX/Assets/Stands/MagiciansRed/";
	const string S = "TBARX/Assets/Sounds/MagiciansRed/";
	static readonly StandKit kit = new()
	{
		Id = StandId.MagiciansRed,
		PlaceholderTexture = A + "MRIdle",
		Ranged = true,
		Magi = true,
		AutoMult = 0.9f,
		DamageMult = 0.88f,
		RushDpsMult = StandLevels.MagiFalconMult * StandLevels.MagiThrowTicks / 68f,
		MinRangeTiles = 20f,
		MaxRangeTiles = 50f,
		IdleBack = 26,
		AuraColor = new Color(255, 110, 30),
		Tint = new Color(255, 150, 60),
		Idle = new Sheet(A + "MRIdle", 7, 6f, true),
		Spawn = new Sheet(A + "MRSpawn", 23, 3f) { OffX = 4f,
			Durations = new float[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 5, 5, 5, 5, 5, 5, 5, 6 } },
		Despawn = new Sheet(A + "MRDespawn", 7, 4f),
		SndSpawn = S + "MRFlare",
		SndSpawn2 = S + "MRSummon",
		Spawn2Frame = 15,
		Throw1 = new Sheet(A + "MRThrow1", 6, StandLevels.MagiThrowTicks / 6f) { OffX = -21f, OffY = -5f, HitFrame = 5 },
		Throw2 = new Sheet(A + "MRThrow2", 8, StandLevels.MagiThrowTicks / 8f) { OffX = -17f, OffY = -5f, HitFrame = 6 },
		FalconCharge = new Sheet(A + "MRFalconCharge", 27, 2.5f) { OffX = 1f, OffY = -1f },
		FalconFireFrame = 21,
		FlameInto = new Sheet(A + "MRFlameInto", 16, 6f) { OffX = -2f, OffY = 5f,
			Durations = new float[] { 11, 11, 11, 11, 11, 11, 11, 11, 11, 6, 5, 5, 5, 5, 6, 6 } },
		FlameBoomFrame = 9,
		FlameLoop = new Sheet(A + "MRFlameLoop", 4, 4f, true) { OffX = -4f, OffY = -8f },
		SndFlameInto = S + "MRFlameInto",
		SndFlameActive = S + "MRFlameActive",
		CrossInto = new Sheet(A + "MRCrossInto", 10, 5f) { OffX = 1f, OffY = -6f },
		CrossHold = new Sheet(A + "MRCrossInto", 10, 6f, true) { OffX = 1f, OffY = -6f, First = 6 },
		CrossLoop = new Sheet(A + "MRCrossLoop", 4, 5f, true) { OffX = 1f, OffY = -6f },
		CrossHoldFrame = 6,
		CrossTransFrame = 9,
		SndCrossInto = S + "MRCrossInto",
		SndCrossFlare = S + "MRFlare",
		SndCrossExplosion = S + "MRCrossExplosion",
		FistFront = A + "MRFireball",
		FistBack = A + "MRFireball",
	};
	protected override StandKit Kit => kit;
	public static StandKit Data => kit;
}
