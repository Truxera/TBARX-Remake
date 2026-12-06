using Microsoft.Xna.Framework;
using TBARX.Common;

namespace TBARX.Content;

public sealed class FinisherStep
{
	public Sheet Sheet;
	public int HitFrame = -1;
	public float Weight;
	public float Knockback;
	public int Limit = -1;
	public bool Charge, Heavy;
	public float[] Box;
	public float Gap = -1f;
	public int ChargeFrom = -1;
	public int BreakFrame = -1;
	public bool Erase;
	public bool Impale, ImpaleEnd;
	public int Ticks => Sheet.Ticks(Limit);
	public FinisherStep(Sheet s, int hit = -1, float weight = 0f, float kb = 0f) { Sheet = s; HitFrame = hit; Weight = weight; Knockback = kb; }
}

public sealed class StandKit
{
	public StandId Id;
	public string PlaceholderTexture;
	public float DamageMult = 1f;
	public float MaxRangeTiles = 30f;
	public float RushArmorPen = 1f;
	public float MaxTsSeconds = 5f;
	public int PunchHitFrame = 1;
	public bool GlideSpawn;
	public int IdleBack = 28;
	public Color Tint = Color.White;
	public Color AuraColor = new Color(255, 0, 255);
	public bool FadeSpawn;

	public Sheet Spawn, Despawn, Idle, PunchA, PunchB, RushM, RushU, RushD;
	public Sheet PoseTrans, PoseIdle, BlockTrans, BlockIdle, KnifeThrow;
	public Sheet PoseBack;
	public string FistFront, FistBack;

	public bool Directional;
	public float DirAngle = 0.61f;
	public Sheet PunchUA, PunchUB, PunchDA, PunchDB;
	public FinisherStep[] BlockCounter;
	public FinisherStep[] Finisher;
	public int FinisherAfterTicks = 180;
	public float FinisherDpsMult = 1.15f;
	public bool WeaponFinisher;
	public Sheet WeaponGet, WeaponIdle, WeaponDespawn;
	public int WeaponGetSnd1 = -1, WeaponGetSnd2 = -1;
	public int WeaponDespawnSoundTick;
	public bool DashFinisher;

	public string SndSpawn, SndTsSignal, SndTsRestore, SndTeleport, SndDespawn;
	public float VolSpawn = 1f, VolSignal = 1f, VolRestore = 1f, VolTeleport = 1f, VolDespawn = 1f;
	public int DespawnSoundTick = -1;
	public int CastTicks;
	public int RestoreTicks = 100;
	public string SndTick; public float VolTick = 1f;

	public bool HasBlock, HasTeleport, ThrowsKnives;
	public int KnifeThrowTick = 40;
	public int TeleportFrames = 7;

	public float MinRangeTiles = StandLevels.MinRangeTiles;
	public float SpawnBackExtra;

	public bool Ranged;
	public float RushDpsMult = StandLevels.BarrageDpsMultiplier;
	public float AutoMult = 1f;
	public float AccuracyComp = 1f;
	public Sheet ShootLU, ShootLF, ShootLD, ShootRU, ShootRF, ShootRD;
	public Sheet BuffInto, BuffPose, SplashInto, SplashEnd;
	public string SndBuff, SndSplash;
	public float VolBuff = 1f, VolSplash = 1f;

	public bool HasTimeSkip, HasCut;
	public Sheet BigSkip;
	public Sheet CutStart, CutIdle, CutAttack;
	public int CutHitFrame = 3;
	public string SndSkip, SndCut;
	public float VolSkip = 1f, VolCut = 1f;

	public bool Chariot;
	public float CombatGap = 34f;
	public Sheet[] Thrusts, ThrustsRush;
	public int[] ThrustHit;
	public Sheet Counter, CounterLoop, Circle, DashPrep, DashHold, DashFinal;
	public int[] CircleHits;
	public int CircleTeleportFrame = 6;
	public int DashMoveFrame = 5, DashHitFrame = 12;
	public string SndParry, SndParryHit, SndDashInto, SndDashFinal;
	public float VolParry = 1f, VolParryHit = 1f, VolDashInto = 1f, VolDashFinal = 1f;

	public string SndSpawn2; public float VolSpawn2 = 1f; public int Spawn2Frame = -1;

	public bool Magi;
	public Sheet Throw1, Throw2, FalconCharge, FlameInto, FlameLoop, CrossInto, CrossHold, CrossLoop;
	public int FalconFireFrame = 21, FlameBoomFrame = 9, CrossHoldFrame = 6, CrossTransFrame = 9;
	public string SndFlameInto, SndFlameActive, SndCrossInto, SndCrossFlare, SndCrossExplosion;
	public float VolFlameInto = 1f, VolFlameActive = 1f, VolCrossInto = 1f, VolCrossFlare = 1f, VolCrossExplosion = 1f;
}
