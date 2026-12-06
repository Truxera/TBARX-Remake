using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public abstract partial class StandMinion : ModProjectile
{
	protected abstract StandKit Kit { get; }
	public override string Texture => Kit.PlaceholderTexture;

	readonly Animator anim = new();
	readonly AttackCycle cycle = new();
	readonly BlockToggle blk = new();
	readonly TimeStopSequencer ts = new();
	readonly TeleportSequencer tp = new();

	sealed class Fist { public float X, Y, Speed, Opacity = 1f, Scale = 1f; public bool Flip, Alt; }
	readonly List<Fist> fists = new();
	Vector2 rushDir = Vector2.UnitX;
	int atkCat, rushTicks, finStep = -1, finT;
	int rushCat, despawnTick, punchDmg, barrageDmg, blockHeld, notArrived;
	bool blockWasActive;
	float presence;
	float chargeGlow;

	bool init, spawnDone, despawning, facingRight, inCombat, spawn2Played;
	int hitActive, combatSide = 1, knifeTick = -1, tickCount;
	bool knifeThrown;
	NPC curTarget;

	enum CutPhase { Off, Start, Hold, Attack }
	CutPhase cut;
	NPC cutTarget;
	Vector2 cutTargetPos;
	bool cutHit;
	int cutSide = 1;
	enum SkipPhase { Off, Cast, Active }
	SkipPhase skip;
	SlotId skipSlot = SlotId.Invalid;
	public bool CurrentlyBlocking => blk.Phase != BlockPhase.Off;
	public bool IsTransitioning => !init || !spawnDone || despawning;

	static readonly Dictionary<string, Texture2D> texCache = new();
	static Texture2D Tex(string path)
	{
		if (Main.dedServ) return null;
		if (!texCache.TryGetValue(path, out var t) || t == null || t.IsDisposed)
			texCache[path] = t = ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad).Value;
		return t;
	}

	public override void Unload() { texCache.Clear(); softLine = null; }

	public override void SetStaticDefaults()
	{
		Main.projFrames[Type] = 1;
		ProjectileID.Sets.MinionTargettingFeature[Type] = true;
	}

	public override void SetDefaults()
	{
		Projectile.width = 28;
		Projectile.height = 44;
		Projectile.friendly = true;
		Projectile.minion = true;
		Projectile.minionSlots = 0f;
		Projectile.DamageType = DamageClass.Summon;
		Projectile.penetrate = -1;
		Projectile.tileCollide = false;
		Projectile.ignoreWater = true;
		Projectile.netImportant = true;
		Projectile.usesLocalNPCImmunity = true;
		Projectile.localNPCHitCooldown = 5;
		Projectile.knockBack = 2f;
		Projectile.timeLeft = 2;
	}

	public override bool ShouldUpdatePosition() => false;

	bool KcBusy => cut != CutPhase.Off || skip != SkipPhase.Off;

	public bool Skill1Pressed(StandPlayer sp, bool remote = false)
	{
		if (!init || !spawnDone || despawning) return false;
		Player owner = Main.player[Projectile.owner];
		if (Kit.Magi) return MrSkill1(sp, remote);
		if (Kit.Ranged) return HgSkill1(sp, remote);
		if (Kit.Chariot) return ScSkill1(sp, remote);
		if (Kit.HasBlock)
		{
			if (ts.Busy || tp.Busy || knifeTick >= 0) return false;
			if (!remote && blk.Phase == BlockPhase.Off && sp.BlockCooldown > 0) { sp.Deny(1); return false; }
			blk.Toggle();
			return true;
		}
		if (Kit.HasTeleport)
		{
			if (!remote && (TimeStopSystem.Frozen || ts.Freezing || sp.TpCooldown > 0)) { sp.Deny(1); return false; }
			if (ts.Busy || blk.Phase != BlockPhase.Off || tp.Busy || tpAim || knifeTick >= 0) return false;
			tpAim = true;
			return true;
		}
		if (Kit.HasCut)
		{
			if (!remote && (sp.TpCooldown > 0 || sp.Skipping)) { sp.Deny(1); return false; }
			if (KcBusy) return false;
			NPC t = remote ? null : FindCutTarget(owner, sp.Level, 260f);
			cut = CutPhase.Start; cutTarget = t; cutTargetPos = t?.Center ?? owner.Center; cutHit = false;
			inCombat = false; fists.Clear();
			anim.Play(Kit.CutStart);
			return true;
		}
		return false;
	}

	bool HasTimeStop => Kit.PoseTrans != null && Kit.CastTicks > 0;

	public bool Skill2Pressed(StandPlayer sp, bool remote = false)
	{
		if (!init || !spawnDone || despawning) return false;
		if (Kit.Magi) return MrSkill2(sp, remote);
		if (Kit.Ranged) return HgSkill2(sp, remote);
		if (Kit.Chariot) return ScSkill2(sp, remote);
		if (!remote && sp.TsCooldown > 0) { sp.Deny(2); return false; }
		if (Kit.HasTimeSkip)
		{
			if (KcBusy || sp.Skipping || sp.FrozenInTime) return false;
			skip = SkipPhase.Cast; inCombat = false; fists.Clear();
			anim.Play(Kit.BigSkip);
			if (Projectile.owner == Main.myPlayer && Kit.SndSkip != null && !Main.dedServ)
				skipSlot = StandSounds.Play(new SoundStyle(Kit.SndSkip) { Volume = Kit.VolSkip });
			return true;
		}
		if (!HasTimeStop) return false;
		int active = (int)(StandLevels.TimeStopSeconds(sp.Level, Kit.MaxTsSeconds) * 60f);
		if (remote && TimeStopSystem.Frozen)
		{
			if (ts.Phase == TsPhase.Ready) ts.StartJoined(active);
			return true;
		}
		if (TimeStopSystem.Frozen && !TimeStopSystem.IsStopper(Projectile.owner))
		{
			if (ts.Phase != TsPhase.Ready) return false;
			if (!TimeStopSystem.StartFxDone) { if (Projectile.owner == Main.myPlayer) pendingJoin = true; return false; }
			ts.StartJoined(active);
			if (Projectile.owner == Main.myPlayer) TimeStopSystem.RequestBegin(Projectile.owner, Kit.Tint, 0);
			return true;
		}
		if (sp.FrozenInTime) return false;
		if (blk.Phase != BlockPhase.Off || tp.Busy || knifeTick >= 0 || ts.Phase != TsPhase.Ready) return false;
		ts.ChargeTicks = Kit.PoseTrans.Ticks();
		ts.CastTicks = Kit.CastTicks;
		ts.ReturnTicks = (Kit.PoseBack ?? Kit.PoseTrans).Ticks();
		return ts.TryStart(active);
	}

	public override void AI()
	{
		Player owner = Main.player[Projectile.owner];
		var sp = owner.GetModPlayer<StandPlayer>();
		bool mine = Projectile.owner == Main.myPlayer;
		if (!owner.active) { if (mine || Net.Server) Projectile.Kill(); return; }
		if (sp.Stand != Kit.Id) { if (mine) { ForceEnd(sp); Projectile.Kill(); } Projectile.timeLeft = 2; return; }
		if (owner.dead) { if (mine) { sp.Summoned = false; ForceEnd(sp); Projectile.Kill(); } Projectile.timeLeft = 2; return; }
		Projectile.timeLeft = 2;
		lastLocalCenter = Projectile.Center;
		if (sp.FrozenInTime && init && spawnDone && !despawning)
		{
			if (!frozenByOther) { frozenByOther = true; FreezeCancel(sp); }
			return;
		}
		frozenByOther = false;
		if (mine && Net.MP && ++netTimer >= 12) { netTimer = 0; Projectile.netUpdate = true; }
		tickCount++;
		if (!init) Init(owner);
		int lvl = sp.Level;
		if (!sp.Summoned && !despawning && (mine || tickCount > 60)) BeginDespawn(sp);

		DamageClass dmgClass = sp.DmgClassFor(Kit.Id);
		Projectile.DamageType = dmgClass;
		Projectile.minion = dmgClass == DamageClass.Summon;
		Projectile.CritChance = dmgClass == DamageClass.Summon ? 0 : (int)owner.GetTotalCritChance(dmgClass);
		StatModifier sm = StandDamage.Total(owner, dmgClass);
		punchDmg = Math.Max(1, (int)Math.Round(sm.ApplyTo(StandLevels.PunchHit(lvl, Kit.DamageMult))));
		barrageDmg = Math.Max(1, (int)Math.Round(sm.ApplyTo(StandLevels.BarrageHit(lvl, Kit.DamageMult, Kit.RushDpsMult))));
		Projectile.damage = cycle.Barrage && !Kit.Chariot ? barrageDmg : punchDmg;
		Projectile.knockBack = cycle.Barrage || scRush ? 0.3f : 1.5f;
		if (inCombat && finStep >= 0 && Kit.Finisher != null)
		{
			Projectile.damage = Math.Max(1, (int)Math.Round(sm.ApplyTo(FinisherHit(lvl, Kit.Finisher[finStep]))));
			Projectile.knockBack = Kit.Finisher[finStep].Knockback;
		}
		if (hitActive > 0) hitActive--;

		HoldToCancel(owner, sp);
		RangeTick(owner, sp, lvl);
		ts.Tick(sp.Skill2Held);
		blk.Tick();
		if (tpAim)
		{
			if (TimeStopSystem.Frozen || ts.Freezing || sp.FrozenInTime) tpAim = false;
			else if (Projectile.owner == Main.myPlayer && !sp.Skill1Held) { tpAim = false; tp.TryStart(); Net.SendTpGo(Projectile.owner); }
		}
		tp.Tick();
		HandleEvents(owner, sp);
		sp.BlockArmorWanted = blk.ArmorActive ? StandLevels.BlockArmor(lvl) : 0;
		int blockMax = StandLevels.Ticks(StandLevels.BlockSeconds(lvl));
		if (blk.Phase == BlockPhase.On) { if (++blockHeld >= blockMax) blk.Toggle(); }
		else if (blk.Phase == BlockPhase.Off) blockHeld = 0;
		if (blockWasActive && !blk.ArmorActive) sp.SetBlockCooldown(StandLevels.BlockCooldownFor(lvl));
		blockWasActive = blk.ArmorActive;
		sp.BarFill = -1f; sp.BarColor = Kit.Tint;
		if (ts.Phase == TsPhase.Active) sp.BarFill = 1f - (float)ts.Timer / Math.Max(1, ts.ActiveTicks);
		else if (ts.Phase == TsPhase.Warmup || ts.Phase == TsPhase.Hold) sp.BarFill = ts.WarmupProgress;
		else if (ts.Phase == TsPhase.Cast || ts.Phase == TsPhase.Return) sp.BarFill = 1f;
		else if (blk.Phase == BlockPhase.On) { sp.BarFill = 1f - (float)blockHeld / blockMax; sp.BarColor = new Color(120, 190, 255); }
		else if (sp.Skipping) { if (sp.IsLocal) { sp.BarFill = (float)sp.SkipTicks / Math.Max(1, sp.SkipTotal); sp.BarColor = Kit.AuraColor; } }
		else if (sharpTicks > 0) { sp.BarFill = (float)sharpTicks / Math.Max(1, sharpTotal); sp.BarColor = Kit.AuraColor; }
		else if (flameTicks > 0) { sp.BarFill = (float)flameTicks / Math.Max(1, flameTotal); sp.BarColor = Kit.AuraColor; }
		else if (MrCharging) { sp.BarFill = Math.Min(1f, mrTimer / (float)StandLevels.MagiCrossChargeTicks); sp.BarColor = Kit.AuraColor; }
		else if (sc == ScPhase.Stance) { sp.BarFill = (float)scTimer / Math.Max(1, ParryTicks); sp.BarColor = Kit.AuraColor; }
		int holding = Math.Max(cancelHold1, cancelHold2);
		if (holding > 0 && sp.BarFill >= 0f) sp.BarColor = Color.Lerp(sp.BarColor, Color.White, holding / (float)CancelHoldTicks);
		if (Kit.Magi) MrTick(owner, sp, lvl);
		else if (Kit.Ranged) HgTick(owner, sp, lvl);
		sp.LockPlayer = ts.Phase == TsPhase.Cast || ScLocksPlayer;
		sp.NoInteract = ts.Phase == TsPhase.Charge || ts.Phase == TsPhase.Warmup || ts.Phase == TsPhase.Hold || MrCharging;
		presence = despawning ? Math.Max(0f, presence - 0.05f) : Math.Min(1f, presence + 0.05f);
		float glowWant = ts.Phase == TsPhase.Warmup ? ts.WarmupProgress : (ts.Phase == TsPhase.Hold || ts.Phase == TsPhase.Cast) ? 1f : 0f;
		if (sc == ScPhase.DashPrep) glowWant = anim.Frame / (float)Math.Max(1, Kit.DashPrep.Frames - 1);
		if (Kit.Magi)
		{
			if (MrCharging) glowWant = Math.Min(1f, mrTimer / (float)StandLevels.MagiCrossChargeTicks);
			else if (mr == MrPhase.CrossTrans || mr == MrPhase.FlameInto && !mrBoomed) glowWant = mr == MrPhase.CrossTrans ? 1f : anim.Frame / (float)Math.Max(1, Kit.FlameBoomFrame);
			else if (mrFalcon && !mrFired) glowWant = 0.3f + 0.7f * anim.Frame / (float)Math.Max(1, Kit.FalconFireFrame);
			else if (flameTicks > 0) glowWant = 0.55f;
		}
		if (inCombat && finStep >= 0 && Kit.Finisher != null && Kit.Finisher[finStep].Charge) glowWant = Math.Min(1f, finT / (float)Math.Max(1, Kit.Finisher[finStep].Ticks));
		if (SilverFinCharge >= 0f) glowWant = SilverFinCharge;
		if (Kit.WeaponFinisher && WeaponChargeP >= 0f) glowWant = WeaponChargeP;
		chargeGlow = MathHelper.Lerp(chargeGlow, glowWant, 0.15f);
		if (ts.EvWarmupDone) ChargeReadyBurst();
		sp.AuraAlpha = presence; sp.AuraColor = Kit.AuraColor;

		if (despawning)
		{
			facingRight = owner.direction > 0;
			if (Kit.GlideSpawn) MoveSoft(owner.Center + new Vector2(-owner.direction * 12f, -6f), 0.1f);
			else MoveSoft(IdleSpot(owner) + BackExtra(owner), Kit.SpawnBackExtra > 0f ? 0.08f : 0.3f);
			PlayOnce(despawnSheet ?? Kit.Despawn);
			despawnTick++;
			if (despawnTick == despawnSoundTick) Play(Kit.SndDespawn, Kit.VolDespawn);
			if (anim.Finished && presence <= 0f) { Projectile.Kill(); return; }
		}
		else if (!spawnDone)
		{
			facingRight = owner.direction > 0;
			MoveSoft(IdleSpot(owner), Kit.GlideSpawn ? 0.1f : Kit.SpawnBackExtra > 0f ? 0.08f : 0.35f);
			PlayOnce(Kit.Spawn);
			if (Kit.SndSpawn2 != null && !spawn2Played && anim.Frame >= Kit.Spawn2Frame) { spawn2Played = true; Play(Kit.SndSpawn2, Kit.VolSpawn2); }
			if (anim.Finished) { spawnDone = true; anim.Play(Kit.Idle); }
		}
		else if (Kit.Magi) { if (mr != MrPhase.Off) MrSkillState(owner, sp, lvl); else MagiCombatOrIdle(owner, sp, lvl); }
		else if (Kit.Ranged) { if (hg != HgPhase.Off) HgSkillState(owner, sp, lvl); else RangedCombatOrIdle(owner, sp, lvl); }
		else if (sc != ScPhase.Off) ChariotSkillState(owner, sp, lvl);
		else if (skip != SkipPhase.Off) SkipState(owner, sp, lvl);
		else if (cut != CutPhase.Off) CutState(owner, sp, lvl);
		else if (ts.Busy) TimeStopState(owner);
		else if (tp.Busy) TeleportState(owner);
		else if (knifeTick >= 0) KnifeState(owner);
		else if (blk.Phase != BlockPhase.Off || ctrStep >= 0) BlockState(owner);
		else CombatOrIdle(owner, lvl);

		for (int i = fists.Count - 1; i >= 0; i--)
		{
			Fist f = fists[i]; f.X += f.Speed; f.Opacity -= 0.05f;
			if (f.X > 32f || f.Opacity <= 0f) fists.RemoveAt(i);
		}
		if (!Kit.Ranged) ChariotFxTick();
		anim.Tick();
		FinisherNetCheck();
	}

	void Init(Player owner)
	{
		init = true;
		Projectile.Center = Kit.GlideSpawn ? owner.Center + new Vector2(-owner.direction * 10f, -8f) : IdleSpot(owner) + BackExtra(owner);
		facingRight = owner.direction > 0;
		anim.Play(Kit.Spawn);
		blk.InTicks = Kit.BlockTrans?.Ticks() ?? 0;
		blk.OutTicks = blk.InTicks;
		tp.FadeTicks = Kit.Despawn.Ticks(Kit.TeleportFrames);
		tp.AppearTicks = tp.FadeTicks;
		Play(Kit.SndSpawn, Kit.VolSpawn);
	}

	void BeginDespawn(StandPlayer sp)
	{
		despawning = true; inCombat = false; knifeTick = -1;
		ForceEnd(sp);
		despawnSheet = Kit.WeaponFinisher && wp != WPhase.None ? Kit.WeaponDespawn : Kit.Despawn;
		despawnSoundTick = despawnSheet == Kit.Despawn ? Kit.DespawnSoundTick : Kit.WeaponDespawnSoundTick;
		wp = WPhase.None; wStep = 0; finStep = -1;
		anim.Play(despawnSheet);
	}
	Sheet despawnSheet;
	int despawnSoundTick;

	void ForceEnd(StandPlayer sp)
	{
		StopTick();
		ts.Cancel();
		if (ts.EvFreezeEnd)
		{
			if (Projectile.owner == Main.myPlayer) TimeStopSystem.RequestEnd(Projectile.owner);
			sp.SetTsCooldown(StandLevels.TimeStopCooldown(sp.Level));
		}
		if (skip != SkipPhase.Off) EndSkipNow(sp, skip == SkipPhase.Active);
		cut = CutPhase.Off;
		if (Kit.Magi) MrForceEnd(sp);
		else if (Kit.Ranged) HgForceEnd(sp);
		ScForceEnd(sp);
		blk.ForceOff();
		tp.Cancel();
		sp.BlockArmorWanted = 0;
		sp.LockPlayer = false; sp.NoInteract = false;
	}

	public override void OnKill(int timeLeft)
	{
		StopTick();
		StopSkipSound();
		if (skip != SkipPhase.Off && Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
		{
			var osp = Main.player[Projectile.owner].GetModPlayer<StandPlayer>();
			if (osp.Skipping) { osp.EndSkip(); if (Projectile.owner == Main.myPlayer) TimeSkipFx.End(); }
		}
		if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers) Main.player[Projectile.owner].GetModPlayer<StandPlayer>().LockPlayer = false; if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers) Main.player[Projectile.owner].GetModPlayer<StandPlayer>().NoInteract = false;
		if (TimeStopSystem.IsStopper(Projectile.owner) && Projectile.owner == Main.myPlayer)
			TimeStopSystem.RequestEnd(Projectile.owner);
	}

	void HandleEvents(Player owner, StandPlayer sp)
	{
		bool mine = Projectile.owner == Main.myPlayer;
		if (ts.EvFreezeBegin) { if (mine) TimeStopSystem.RequestBegin(owner.whoAmI, Kit.Tint, Kit.CastTicks); Play(Kit.SndTsSignal, Kit.VolSignal, true); }
		if (ts.EvCountdownBegin) PlayTick();
		if (ts.EvFreezeEnd) StopTick();
		if (ts.EvCountdownBegin && Kit.ThrowsKnives && !ts.Joined) { knifeTick = 0; knifeThrown = false; anim.Play(Kit.KnifeThrow); }
		if (ts.EvFreezeEnd) { if (mine) TimeStopSystem.RequestEnd(owner.whoAmI); sp.SetTsCooldown(StandLevels.TimeStopCooldown(sp.Level)); }
		if (tp.EvTeleport) DoTeleport(owner);
		if (tp.EvDone) sp.SetTpCooldown(StandLevels.TeleportCooldown(sp.Level));
	}

	const int CancelHoldTicks = 60;
	int cancelHold1, cancelHold2;
	bool needRelease1 = true, needRelease2 = true;

	void HoldToCancel(Player owner, StandPlayer sp)
	{
		bool h1 = sp.Skill1Held, h2 = sp.Skill2Held;
		if (!h1) needRelease1 = false;
		if (!h2) needRelease2 = false;

		bool active2 = ts.Phase == TsPhase.Active || skip == SkipPhase.Active;
		bool active1 = false;
		if (!active2) { cancelHold2 = 0; if (h2) needRelease2 = true; }
		if (!active1) { cancelHold1 = 0; if (h1) needRelease1 = true; }

		if (active2 && h2 && !needRelease2) cancelHold2++; else cancelHold2 = 0;
		if (active1 && h1 && !needRelease1) cancelHold1++; else cancelHold1 = 0;

		if (cancelHold2 >= CancelHoldTicks)
		{
			cancelHold2 = 0; needRelease2 = true;
			if (ts.Phase == TsPhase.Active) ts.Timer = ts.ActiveTicks;
			else if (skip == SkipPhase.Active) EndSkipNow(sp, true);
		}
	}

	int netTimer;
	bool frozenByOther, pendingJoin;
	Vector2 lastLocalCenter;

	void FreezeCancel(StandPlayer sp) => TimeStoppedByOther();

	public void TimeStoppedByOther()
	{
		frozenByOther = true;
		var sp = Main.player[Projectile.owner].GetModPlayer<StandPlayer>();
		bool casting = HasTimeStop && (ts.Phase == TsPhase.Charge || ts.Phase == TsPhase.Warmup || ts.Phase == TsPhase.Hold || ts.Phase == TsPhase.Cast);
		if (ts.Phase != TsPhase.Active)
		{
			ts.Cancel();
			ts.EvFreezeEnd = false; ts.EvAborted = false;
		}
		if (casting)
		{
			StopTick();
			chargeGlow = 0f;
			anim.Play(Kit.Idle);
			if (Projectile.owner == Main.myPlayer) pendingJoin = true;
		}
		sp.LockPlayer = false; sp.NoInteract = false;
	}

	public void FreezeSounds(bool frozen)
	{
		if (Main.dedServ) return;
		if (skip != SkipPhase.Off) FreezeSound(skipSlot, frozen);
		if (Kit.Magi && mr != MrPhase.Off) FreezeSound(crossSlot, frozen);
	}

	static void FreezeSound(SlotId slot, bool frozen)
	{
		if (!slot.IsValid || !SoundEngine.TryGetActiveSound(slot, out var snd)) return;
		if (frozen && snd.IsPlaying) snd.Pause();
		else if (!frozen && !snd.IsPlaying) snd.Resume();
	}

	public void TryPendingJoin(StandPlayer sp)
	{
		if (!pendingJoin || Projectile.owner != Main.myPlayer) return;
		if (!TimeStopSystem.Frozen || despawning || TimeStopSystem.IsStopper(Projectile.owner)) { pendingJoin = false; return; }
		if (!TimeStopSystem.StartFxDone || !init || !spawnDone || ts.Phase != TsPhase.Ready) return;
		pendingJoin = false;
		if (Skill2Pressed(sp)) Net.SendSkillPress(Projectile.owner, 2);
	}

	public void RemoteJoined(int activeTicks)
	{
		if (Projectile.owner == Main.myPlayer || !HasTimeStop) return;
		if (ts.Phase != TsPhase.Ready && ts.Phase != TsPhase.Active) ts.Cancel();
		if (ts.Phase == TsPhase.Ready) ts.StartJoined(activeTicks);
		anim.Play(Kit.Idle);
	}

	public void RemoteLeft()
	{
		if (Projectile.owner == Main.myPlayer) return;
		if (ts.Phase == TsPhase.Active) ts.Cancel();
	}

	public int JoinTicks(StandPlayer sp) => (int)(StandLevels.TimeStopSeconds(sp.Level, Kit.MaxTsSeconds) * 60f);

	public void PlayRestoreSound() => Play(Kit.SndTsRestore, Kit.VolRestore, true);

	public void RemoteCutDo(int target, int side, Vector2 standPos, Vector2 from, Vector2 to)
	{
		if (Projectile.owner == Main.myPlayer) return;
		CrimsonBurst(from, 22);
		CrimsonBurst(to, 22);
		CutTrail(from, to);
		if (target < 0) { cut = CutPhase.Off; anim.Play(Kit.Idle); return; }
		cutTarget = target < Main.maxNPCs ? Main.npc[target] : null;
		cutSide = side; cutTargetPos = cutTarget?.Center ?? standPos;
		Projectile.Center = standPos; facingRight = side < 0;
		cut = CutPhase.Attack; cutHit = false;
		anim.Play(Kit.CutAttack);
		Play(Kit.SndCut, Kit.VolCut);
	}

	public void RemoteTpGo()
	{
		if (Projectile.owner == Main.myPlayer || !Kit.HasTeleport) return;
		tpAim = false;
		if (!tp.Busy) tp.TryStart();
	}

	public void RemoteCutCancel()
	{
		if (Projectile.owner == Main.myPlayer || cut == CutPhase.Attack) return;
		cut = CutPhase.Off; anim.Play(Kit.Idle);
	}

	public override void SendExtraAI(System.IO.BinaryWriter writer) { writer.Write(facingRight); writer.Write((byte)wp); writer.Write((byte)wStep); writer.Write((sbyte)(Kit.WeaponFinisher ? -1 : finStep)); writer.Write((byte)finDash); writer.Write(finBack); }
	public override void ReceiveExtraAI(System.IO.BinaryReader reader)
	{
		facingRight = reader.ReadBoolean();
		ReceiveWeapon((WPhase)reader.ReadByte(), reader.ReadByte());
		ReceiveFinisher(reader.ReadSByte());
		netFinDash = reader.ReadByte(); netFinBack = reader.ReadBoolean();
		if (Projectile.owner != Main.myPlayer && lastLocalCenter != Vector2.Zero && Vector2.Distance(lastLocalCenter, Projectile.Center) < 56f)
			Projectile.Center = lastLocalCenter;
	}

	void TimeStopState(Player owner)
	{
		facingRight = owner.direction > 0;
		MoveSoft(owner.Center + new Vector2(owner.direction * 38f, -8f), 0.2f);
		switch (ts.Phase)
		{
			case TsPhase.Charge: PlayIf(Kit.PoseTrans); break;
			case TsPhase.Warmup: PlayIf(Kit.PoseIdle); ChargeFx(ts.WarmupProgress); break;
			case TsPhase.Hold: PlayIf(Kit.PoseIdle); ChargeFx(1f); break;
			case TsPhase.Cast: HoldLast(Kit.PoseTrans); break;
			case TsPhase.Return: PlayIf(Kit.PoseBack ?? Kit.PoseTrans, true); break;
		}
	}

	void SkipState(Player owner, StandPlayer sp, int lvl)
	{
		facingRight = owner.direction > 0;
		if (skip == SkipPhase.Cast)
		{
			MoveSoft(owner.Center + new Vector2(owner.direction * 38f, -8f), 0.2f);
			PlayOnce(Kit.BigSkip);
			if (anim.Finished)
			{
				skip = SkipPhase.Active; skipWait = 0;
				sp.StartSkip(StandLevels.Ticks(StandLevels.TimeSkipSeconds(lvl)));
				if (Projectile.owner == Main.myPlayer) TimeSkipFx.Begin();
				anim.Play(Kit.Idle);
			}
			return;
		}
		MoveSoft(IdleSpot(owner), 0.2f);
		PlayIf(Kit.Idle);
		if (!Main.dedServ && skipSlot.IsValid && SoundEngine.TryGetActiveSound(skipSlot, out var snd))
			snd.Volume = Math.Min(1f, sp.SkipTicks / 72f);
		if (!sp.IsLocal)
		{
			if (sp.SkipTicks > 0) sp.SkipTicks--;
			if (sp.NetSkipping) { skipWait = -1; return; }
			if (skipWait >= 0 && ++skipWait < 90) return;
		}
		if (!sp.Skipping) EndSkipNow(sp, true);
	}
	int skipWait;

	void EndSkipNow(StandPlayer sp, bool startCooldown)
	{
		StopSkipSound();
		bool was = sp.Skipping || skip == SkipPhase.Active;
		sp.EndSkip();
		if (was && Projectile.owner == Main.myPlayer) TimeSkipFx.End();
		skip = SkipPhase.Off;
		if (startCooldown) sp.SetTsCooldown(StandLevels.TimeSkipCooldown(sp.Level));
		anim.Play(Kit.Idle);
	}

	void StopSkipSound()
	{
		if (Main.dedServ || !skipSlot.IsValid) return;
		if (SoundEngine.TryGetActiveSound(skipSlot, out var snd)) snd.Stop();
		skipSlot = SlotId.Invalid;
	}

	float CutReach(int lvl) => StandLevels.TeleportReachTiles(lvl) * 16f;

	NPC FindCutTarget(Player owner, int lvl, float radius, float reachOverride = -1f)
	{
		if (Projectile.owner != Main.myPlayer) return null;
		Vector2 m = Main.MouseWorld;
		float reach = reachOverride > 0f ? reachOverride : CutReach(lvl);
		Vector2 dm = m - owner.Center;
		if (dm.Length() > reach) m = owner.Center + dm.SafeNormalize(Vector2.UnitX) * reach;
		NPC best = null; float bd = radius;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n) || Vector2.Distance(owner.Center, n.Center) > reach) continue;
			Rectangle hb = n.Hitbox;
			float dx = Math.Max(0f, Math.Max(hb.Left - m.X, m.X - hb.Right));
			float dy = Math.Max(0f, Math.Max(hb.Top - m.Y, m.Y - hb.Bottom));
			float d = (float)Math.Sqrt(dx * dx + dy * dy);
			if (d < bd) { bd = d; best = n; }
		}
		return best;
	}

	void RetargetNearMouse(Player owner, int lvl)
	{
		if (Projectile.owner != Main.myPlayer) return;
		NPC n = FindCutTarget(owner, lvl, 200f);
		if (n == null) { if (cutTarget != null && !Valid(cutTarget)) cutTarget = null; return; }
		if (cutTarget == null || !Valid(cutTarget) || n == cutTarget) { cutTarget = n; cutTargetPos = n.Center; return; }
		float dNew = Vector2.Distance(Main.MouseWorld, n.Center), dOld = Vector2.Distance(Main.MouseWorld, cutTarget.Center);
		if (dNew < dOld - 12f) { cutTarget = n; cutTargetPos = n.Center; }
	}

	void CutState(Player owner, StandPlayer sp, int lvl)
	{
		bool held = Projectile.owner == Main.myPlayer && sp.Skill1Held;
		if (cut != CutPhase.Attack && cutTarget != null && Valid(cutTarget) && Projectile.owner == Main.myPlayer && Vector2.Distance(owner.Center, cutTarget.Center) > CutReach(lvl) + cutTarget.width * 0.5f) cutTarget = null;
		if (cutTarget != null && Valid(cutTarget)) cutTargetPos = cutTarget.Center;
		else if (cut != CutPhase.Attack && cutTarget != null && !Valid(cutTarget) && held) cutTarget = null;
		switch (cut)
		{
			case CutPhase.Start:
				facingRight = cutTarget != null ? cutTargetPos.X > owner.Center.X : owner.direction > 0;
				MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 34f, -8f), 0.2f);
				PlayOnce(Kit.CutStart);
				if (held || cutTarget == null) RetargetNearMouse(owner, lvl);
				if (anim.Finished)
				{
					if (held || Projectile.owner != Main.myPlayer) { cut = CutPhase.Hold; anim.Play(Kit.CutIdle); }
					else ExecuteCut(owner, sp, lvl);
				}
				break;
			case CutPhase.Hold:
				facingRight = cutTarget != null ? cutTargetPos.X > owner.Center.X : owner.direction > 0;
				MoveSoft(owner.Center + new Vector2((facingRight ? 1f : -1f) * 34f, -8f), 0.2f);
				PlayIf(Kit.CutIdle);
				RetargetNearMouse(owner, lvl);
				if (!held && Projectile.owner == Main.myPlayer) ExecuteCut(owner, sp, lvl);
				break;
			case CutPhase.Attack:
				if (cutTarget != null && Valid(cutTarget))
					MoveSoft(cutTarget.Center + new Vector2(cutSide * (cutTarget.width * 0.5f + 30f), -6f), 0.5f);
				facingRight = cutSide < 0;
				PlayOnce(Kit.CutAttack);
				if (!cutHit && anim.Frame >= Kit.CutHitFrame) { cutHit = true; StrikeCut(owner); }
				if (anim.Finished) { cut = CutPhase.Off; anim.Play(Kit.Idle); }
				break;
		}
	}

	void ExecuteCut(Player owner, StandPlayer sp, int lvl)
	{
		if (cutTarget == null) { cut = CutPhase.Off; anim.Play(Kit.Idle); Net.SendCutCancel(Projectile.owner); return; }
		bool alive = Valid(cutTarget);
		Vector2 tc = cutTargetPos;
		float tw = alive ? cutTarget.width : 30f;
		float bottom = alive ? cutTarget.Bottom.Y : tc.Y + 15f;
		int side = Math.Sign(tc.X - owner.Center.X);
		if (side == 0) side = owner.direction;
		if (!FindSpotNear(owner, tc, tw, bottom, side, out Vector2 dest) && !FindSpotNear(owner, tc, tw, bottom, -side, out dest))
		{
			sp.Deny(1); cut = CutPhase.Off; anim.Play(Kit.Idle); Net.SendCutCancel(Projectile.owner); return;
		}
		if (dest.X + owner.width / 2f < tc.X) side = -1; else side = 1;
		Vector2 from = owner.Center;
		CrimsonBurst(owner.Center, 22);
		owner.RemoveAllGrapplingHooks();
		owner.position = dest;
		Net.SyncTeleport(owner);
		owner.velocity = Vector2.Zero;
		owner.fallStart = (int)(owner.position.Y / 16f);
		owner.direction = -side;
		owner.immune = true;
		owner.immuneNoBlink = false;
		owner.immuneTime = Math.Max(owner.immuneTime, 60);
		CrimsonBurst(owner.Center, 22);
		CutTrail(from, owner.Center);
		sp.SetTpCooldown(StandLevels.CutCooldown(lvl));
		if (Projectile.owner == Main.myPlayer) TimeSkipFx.CutFlash();
		if (alive)
		{
			Play(Kit.SndCut, Kit.VolCut);
			cutSide = side;
			Projectile.Center = tc + new Vector2(side * (tw * 0.5f + 30f), -6f);
			facingRight = side < 0;
			cut = CutPhase.Attack; cutHit = false;
			anim.Play(Kit.CutAttack);
			Net.SendCutDo(Projectile.owner, cutTarget.whoAmI, side, Projectile.Center, from, owner.Center);
		}
		else { cut = CutPhase.Off; anim.Play(Kit.Idle); Net.SendCutDo(Projectile.owner, -1, side, Projectile.Center, from, owner.Center); }
	}

	bool FindSpotNear(Player owner, Vector2 tc, float tw, float bottom, int side, out Vector2 dest)
	{
		Vector2 basePos = new Vector2(tc.X + side * (tw * 0.5f + owner.width * 0.5f + 12f) - owner.width * 0.5f, bottom - owner.height);
		for (int i = 0; i <= 12; i++)
		{
			dest = basePos + new Vector2(0f, -i * 8f);
			if (!Collision.SolidCollision(dest, owner.width, owner.height)) return true;
		}
		dest = Vector2.Zero;
		return false;
	}

	void StrikeCut(Player owner)
	{
		if (cutTarget == null || !Valid(cutTarget)) return;
		CrimsonBurst(cutTarget.Center, 20);
		if (!Main.dedServ)
			for (int i = 0; i < 16; i++)
			{
				float a = MathHelper.Lerp(-1.1f, 1.1f, i / 15f) + (cutSide < 0 ? 0f : MathHelper.Pi);
				Vector2 dir = a.ToRotationVector2();
				Dust d = Dust.NewDustPerfect(cutTarget.Center + dir * 26f, DustID.FireworksRGB, dir * 5f, 0, Color.Lerp(Color.White, Kit.AuraColor, 0.4f), 1.2f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		if (Projectile.owner == Main.myPlayer) TimeSkipFx.CutFlash();
		if (Projectile.owner != Main.myPlayer) return;
		int dmg = Math.Max(1, (int)Math.Round(punchDmg * StandLevels.CutDamageMult));
		var hit = cutTarget.CalculateHitInfo(dmg, -cutSide, true, 6f, owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id), true);
		DamageColor.Strike(owner, cutTarget, hit);
		StandFlask.OnSkillHit(owner, Kit.Id, cutTarget);
		if (cutTarget.active) KcBleed.Apply(cutTarget, KcSkillBleedDamage(owner), Projectile.owner);
		if (!Main.dedServ)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(cutTarget.Center, new Vector2(cutSide, 0f), 6f, 8f, 14, 1200f, "TBARX_KCCut"));
	}

	void CutTrail(Vector2 from, Vector2 to)
	{
		if (Main.dedServ) return;
		float len = Vector2.Distance(from, to);
		int n = Math.Clamp((int)(len / 10f), 6, 60);
		for (int i = 0; i <= n; i++)
		{
			Vector2 at = Vector2.Lerp(from, to, i / (float)n) + Main.rand.NextVector2Circular(6f, 10f);
			Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, Vector2.Zero, 0, Color.Lerp(Kit.AuraColor, new Color(40, 0, 10), Main.rand.NextFloat(0.5f)), Main.rand.NextFloat(0.7f, 1.1f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true; d.fadeIn = 1.2f;
		}
		for (int i = 0; i < 14; i++)
		{
			Dust d = Dust.NewDustPerfect(from + Main.rand.NextVector2Circular(10f, 20f), DustID.Shadowflame, Main.rand.NextVector2Circular(1.5f, 1.5f), 120, default, 1.2f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void CrimsonBurst(Vector2 at, int n)
	{
		if (Main.dedServ) return;
		for (int i = 0; i < n; i++)
		{
			Dust d = Dust.NewDustPerfect(at + Main.rand.NextVector2Circular(12f, 18f), DustID.FireworksRGB, Main.rand.NextVector2Circular(4f, 4f), 0, Color.Lerp(Kit.AuraColor, Color.White, Main.rand.NextFloat(0.4f)), Main.rand.NextFloat(0.8f, 1.3f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void ChargeFx(float p)
	{
		if (Main.dedServ) return;
		int n = p >= 1f ? (tickCount % 3 == 0 ? 1 : 0) : 1 + (int)(p * 3f);
		for (int i = 0; i < n; i++)
		{
			float r = MathHelper.Lerp(110f, 70f, p) + Main.rand.NextFloat(20f);
			Vector2 dir = Main.rand.NextVector2Unit();
			Vector2 at = Projectile.Center + dir * r;
			Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, -dir * MathHelper.Lerp(3f, 7f, p), 0, Color.Lerp(Kit.Tint, Color.White, Main.rand.NextFloat(0.3f)), MathHelper.Lerp(0.7f, 1.2f, p)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (p > 0.6f && Main.rand.NextBool(4))
		{
			Dust d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(14f, 18f), DustID.FireworksRGB, Main.rand.NextVector2Circular(1f, 1f), 0, Color.White, 0.9f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void ChargeReadyBurst()
	{
		if (Main.dedServ) return;
		for (int i = 0; i < 30; i++)
		{
			Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(3f, 8f);
			Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, v, 0, Color.Lerp(Kit.Tint, Color.White, Main.rand.NextFloat(0.5f)), 1.3f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(Projectile.Center, Main.rand.NextVector2Unit(), 3f, 8f, 12, 1500f, "TBARX_TsReady"));
	}

	void TeleportState(Player owner)
	{
		MoveSoft(IdleSpot(owner), 0.2f);
		if (tp.Phase == TpPhase.Fade) PlayIf(Kit.Despawn, false, Kit.TeleportFrames);
		else PlayIf(Kit.Despawn, true, Kit.TeleportFrames);
	}

	void KnifeState(Player owner)
	{
		facingRight = owner.direction > 0;
		MoveSoft(owner.Center + new Vector2(owner.direction * 38f, -8f), 0.2f);
		knifeTick++;
		if (!knifeThrown && knifeTick >= Kit.KnifeThrowTick) { knifeThrown = true; ThrowKnives(); }
		if (anim.Finished && knifeTick > 4) { knifeTick = -1; anim.Play(Kit.Idle); }
	}

	int ctrStep = -1, ctrT, ctrTarget = -1;

	public bool TryBlockCounter(int npcIdx, int step = -1, bool remote = false)
	{
		if (Kit.BlockCounter == null || ctrStep >= 0 || despawning || npcIdx < 0 || npcIdx >= Main.maxNPCs) return false;
		if (!remote && !blk.ArmorActive) return false;
		NPC n = Main.npc[npcIdx];
		if (!n.active || n.friendly || n.dontTakeDamage) return false;
		if (step < 0 || step >= Kit.BlockCounter.Length) step = Main.rand.Next(Kit.BlockCounter.Length);
		ctrStep = step; ctrT = 0; ctrTarget = npcIdx; atkCat = 0;
		blk.SkipIn();
		var st = Kit.BlockCounter[step];
		anim.Play(st.Sheet, false, st.Limit);
		if (!remote) Net.SendBlockCounter(Projectile.owner, npcIdx, step);
		return true;
	}

	void CounterTick(Player owner)
	{
		var st = Kit.BlockCounter[ctrStep];
		NPC n = ctrTarget >= 0 && ctrTarget < Main.maxNPCs && Main.npc[ctrTarget].active ? Main.npc[ctrTarget] : null;
		if (!anim.Is(st.Sheet, false, st.Limit)) anim.Play(st.Sheet, false, st.Limit);
		ctrT++;
		int hitTick = Math.Max(1, st.Sheet.Ticks(st.HitFrame));
		if (n != null)
		{
			int side = owner.Center.X >= n.Center.X ? 1 : -1;
			Vector2 anchor = n.Center + new Vector2(side * (n.width * 0.5f + Kit.CombatGap), 0f);
			Projectile.Center = ctrT < hitTick ? Vector2.Lerp(Projectile.Center, anchor, 0.45f) : Vector2.Lerp(Projectile.Center, anchor, 0.25f);
			Projectile.velocity = Vector2.Zero;
			facingRight = n.Center.X > Projectile.Center.X;
		}
		else MoveSoft(owner.Center + new Vector2(owner.direction * 38f, -8f), 0.22f);
		if (ctrT == hitTick && n != null)
		{
			Impact(0.05f - 0.3f + Main.rand.NextFloat(-0.05f, 0.05f), 0.3f);
			FinisherStrongFx();
			if (Projectile.owner == Main.myPlayer && Valid(n))
			{
				int lvl = owner.GetModPlayer<StandPlayer>().Level;
				var dc = owner.GetModPlayer<StandPlayer>().DmgClassFor(Kit.Id);
				int dmg = Math.Max(1, (int)Math.Round(StandDamage.Total(owner, dc).ApplyTo(FinisherHitFor(Kit, lvl, st) * StandLevels.BlockCounterMult)));
				FinStrike(owner, n, dmg, st.Knockback);
			}
		}
		if (ctrT >= st.Ticks) { ctrStep = -1; ctrTarget = -1; anim.Play(blk.Phase == BlockPhase.On ? Kit.BlockIdle : Kit.Idle); }
	}

	void BlockState(Player owner)
	{
		if (ctrStep >= 0) { CounterTick(owner); return; }
		if (blk.Phase == BlockPhase.Off) return;
		facingRight = owner.direction > 0;
		MoveSoft(owner.Center + new Vector2(owner.direction * 38f, -8f), 0.22f);
		switch (blk.Phase)
		{
			case BlockPhase.In: PlayIf(Kit.BlockTrans); break;
			case BlockPhase.On: PlayIf(Kit.BlockIdle); break;
			case BlockPhase.Out: PlayIf(Kit.BlockTrans, true); break;
		}
	}

	void CombatOrIdle(Player owner, int lvl)
	{
		float range = StandLevels.RangeTiles(lvl, Kit.MaxRangeTiles, Kit.MinRangeTiles) * 16f;
		NPC t = FindTarget(owner, range);
		if (t == null) curTarget = null;
		if (Kit.WeaponFinisher && wp != WPhase.None) { WeaponState(owner, t); return; }
		if (!inCombat && t != null)
		{
			inCombat = true; cycle.Reset(); ScResetCombat(); notArrived = 0; finStep = -1; rushTicks = 0; atkCat = 0;
			combatSide = owner.Center.X >= t.Center.X ? 1 : -1;
		}
		if (inCombat)
		{
			if (t != null) curTarget = t;
			if (curTarget != null)
			{
				float dx = owner.Center.X - curTarget.Center.X;
				if (Math.Abs(dx) > 24f) combatSide = dx > 0f ? 1 : -1;
			}
			if (Kit.DashFinisher && finStep >= 0) { SilverFinTick(owner, t); return; }
			if (Kit.Directional && finStep < 0 && curTarget != null && (!cycle.InPunch || cycle.Barrage)) atkCat = AngleCat(owner, curTarget, atkCat);
			if (finStep >= 0) atkCat = 0;
			Vector2 anchor = curTarget != null ? AttackAnchor(curTarget) : Projectile.Center;
			bool arrived = Vector2.Distance(Projectile.Center, anchor) < 60f;
			MoveFast(anchor);
			if (arrived) notArrived = 0;
			else if (++notArrived > 40 && curTarget != null) { Projectile.Center = anchor; notArrived = 0; }
			if (curTarget != null && Math.Abs(curTarget.Center.X - Projectile.Center.X) > 6f)
				facingRight = curTarget.Center.X > Projectile.Center.X;

			if (Kit.Chariot) { if (arrived || scInAttack || scRush || t == null) ChariotAttack(t); else PlayIf(Kit.Idle); }
			else if (finStep >= 0) FinisherTick(t);
			else if (arrived || cycle.InPunch || cycle.Barrage || t == null)
			{
				if (!cycle.InPunch && !cycle.Barrage)
				{
					Sheet ps = PunchSheet();
					cycle.PunchPeriod = StandLevels.PunchTicks;
					cycle.HitTick = Math.Max(1, ps.Ticks(ps.HitFrame >= 0 ? ps.HitFrame : Kit.PunchHitFrame));
				}
				cycle.BarrageInterval = 6; cycle.BarrageDelay = 4;
				cycle.Tick(t != null);
				if (cycle.EvEnded) EndCombat();
				else
				{
					if (cycle.EvHit) { hitActive = 2; HitSparks(); }
					if (cycle.EvStartPunch) anim.Play(PunchSheet());
					float ip = Kit.Id == StandId.KingCrimson ? -0.25f : Kit.Id == StandId.TheWorld ? -0.05f : 0.05f;
					if (cycle.EvHit && !cycle.Barrage) Impact(ip - 0.12f + Main.rand.NextFloat(-0.06f, 0.06f), 0.2f);
					if (cycle.Barrage && cycle.EvHit) Impact(ip + 0.25f + Main.rand.NextFloat(-0.1f, 0.15f), 0.17f);
					if (cycle.Barrage) { RushAnim(t ?? curTarget); MeleeRushFx(cycle.EvHit); }
					if (cycle.Barrage) { if (++rushTicks >= Kit.FinisherAfterTicks && Kit.Finisher != null && t != null) { if (Projectile.owner == Main.myPlayer) { if (Kit.WeaponFinisher) StartWeaponGet(); else StartFinisher(); } } }
					else rushTicks = 0;
				}
			}
			else PlayIf(Kit.Idle);
		}
		if (!inCombat)
		{
			facingRight = owner.direction > 0;
			MoveSoft(IdleSpot(owner), 0.14f);
			PlayIf(Kit.Idle);
		}
	}

	void EndCombat()
	{
		inCombat = false; curTarget = null; fists.Clear(); anim.Play(Kit.Idle);
		cycle.Reset(); finStep = -1; rushTicks = 0; atkCat = 0;
	}

	Sheet PunchSheet()
	{
		bool r = cycle.RightHand;
		if (atkCat == 1 && Kit.PunchUA != null) return r ? Kit.PunchUB : Kit.PunchUA;
		if (atkCat == 2 && Kit.PunchDA != null) return r ? Kit.PunchDB : Kit.PunchDA;
		return r ? Kit.PunchB : Kit.PunchA;
	}

	static int AngleCat(Player owner, NPC t, int cur)
	{
		Vector2 d = t.Center - owner.Center;
		float a = (float)Math.Atan2(-d.Y, Math.Abs(d.X));
		const float enter = 0.52f, leave = 0.35f;
		if (cur == 1 && a > leave) return 1;
		if (cur == 2 && a < -leave) return 2;
		return a > enter ? 1 : a < -enter ? 2 : 0;
	}

	Vector2 AttackAnchor(NPC t)
	{
		if (atkCat == 0) return t.Center + new Vector2(combatSide * (t.width * 0.5f + Kit.CombatGap), 0f);
		float a = Kit.DirAngle;
		Vector2 dir = new(combatSide * (float)Math.Cos(a), atkCat == 1 ? (float)Math.Sin(a) : -(float)Math.Sin(a));
		float r = Math.Abs(dir.X) * t.width * 0.5f + Math.Abs(dir.Y) * t.height * 0.5f + Kit.CombatGap;
		return t.Center + dir * r;
	}

	Vector2 AtkDir
	{
		get
		{
			float sx = facingRight ? 1f : -1f;
			if (atkCat == 0) return new Vector2(sx, 0f);
			float a = Kit.DirAngle;
			return new Vector2(sx * (float)Math.Cos(a), atkCat == 1 ? -(float)Math.Sin(a) : (float)Math.Sin(a));
		}
	}

	float FinisherHit(int lvl, FinisherStep st) => FinisherHitFor(Kit, lvl, st);

	public static float FinisherHitFor(StandKit kit, int lvl, FinisherStep st)
	{
		float total = 0f, w = 0f;
		foreach (var s2 in kit.Finisher) { total += s2.Ticks; w += s2.Weight; }
		if (kit.WeaponGet != null) total += kit.WeaponGet.Ticks();
		if (w <= 0f) return 0f;
		float dmg = StandLevels.Dps(lvl) * kit.DamageMult * kit.RushDpsMult * kit.FinisherDpsMult * total / 60f;
		return dmg * st.Weight / w;
	}

	void StartFinisher()
	{
		finStep = 0; finT = 0; rushTicks = 0; atkCat = 0;
		fists.Clear();
		var st = Kit.Finisher[0];
		anim.Play(st.Sheet, false, st.Limit);
	}

	void FinisherTick(NPC t)
	{
		if (t == null && Projectile.owner == Main.myPlayer) { EndCombat(); return; }
		var st = Kit.Finisher[finStep];
		if (!anim.Is(st.Sheet, false, st.Limit)) anim.Play(st.Sheet, false, st.Limit);
		finT++;
		int hitTick = st.HitFrame >= 0 ? Math.Max(1, st.Sheet.Ticks(st.HitFrame)) : -1;
		if (st.Charge) FinisherChargeFx((float)finT / Math.Max(1, st.Ticks));
		if (Kit.Id == StandId.KingCrimson) KcFinisherFx(st);
		if (finT == hitTick && (st.Impale || st.ImpaleEnd)) KcImpaleHit(t, st);
		else if (finT == hitTick)
		{
			hitActive = 3;
			float ip = Kit.Id == StandId.KingCrimson ? -0.25f : Kit.Id == StandId.TheWorld ? -0.05f : 0.05f;
			if (st.Heavy) { Impact(ip - 0.55f, 0.5f); FinisherHeavyFx(); }
			else { Impact(ip - 0.3f + Main.rand.NextFloat(-0.05f, 0.05f), 0.3f); FinisherStrongFx(); }
		}
		if (finT >= st.Ticks)
		{
			finStep++; finT = 0;
			if (finStep >= Kit.Finisher.Length) { finStep = -1; cycle.Reset(); anim.Play(Kit.Idle); netIgnore = 30; }
			else anim.Play(Kit.Finisher[finStep].Sheet, false, Kit.Finisher[finStep].Limit);
		}
	}

	void HitSparks()
	{
		if (Main.dedServ) return;
		Vector2 c = Projectile.Center + AtkDir * 58f;
		bool frozen = TimeStopSystem.Frozen;
		int n = cycle.Barrage ? 1 : 3;
		for (int i = 0; i < n; i++)
		{
			Vector2 vel = frozen ? Vector2.Zero : Main.rand.NextVector2Circular(3f, 3f);
			Dust d = Dust.NewDustPerfect(c + Main.rand.NextVector2Circular(14f, 14f), DustID.GoldCoin, vel, 100, Kit.AuraColor, frozen ? 1.3f : 1.1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	void RushAnim(NPC t)
	{
		Vector2 dir = t != null ? t.Center - Projectile.Center : new Vector2(facingRight ? 1f : -1f, 0f);
		if (dir.LengthSquared() > 1f) rushDir = Vector2.Normalize(dir);
		float dy = dir.Y;
		if (Kit.Directional) { rushCat = atkCat; rushDir = AtkDir; }
		else if (rushCat == 0) { if (dy < -30f) rushCat = 1; else if (dy > 30f) rushCat = 2; }
		else if (Math.Abs(dy) < 14f) rushCat = 0;
		Sheet s = rushCat == 1 ? Kit.RushU : rushCat == 2 ? Kit.RushD : Kit.RushM;
		if (!anim.Is(s)) anim.Play(s);
		if (!Main.dedServ)
			for (int k = 0; k < 2 && fists.Count < 20; k++)
				fists.Add(new Fist { X = -Main.rand.NextFloat(34f, 62f), Y = Main.rand.NextFloat(-30f, 30f), Speed = Main.rand.NextFloat(4.5f, 8f), Flip = Main.rand.NextBool(), Alt = Main.rand.NextBool(), Scale = Main.rand.NextFloat(0.8f, 1.15f) });
	}

	bool Valid(NPC n) => n.active && n.CanBeChasedBy(Projectile);

	static readonly Vector2[] seeFrac = { new(0.5f, 0.5f), new(0.5f, 0.1f), new(0.15f, 0.15f), new(0.85f, 0.15f), new(0.15f, 0.85f), new(0.85f, 0.85f) };
	bool Sees(Player owner, NPC n)
	{
		if (Collision.CanHit(owner.position, owner.width, owner.height, n.position, n.width, n.height)) return true;
		Vector2 a = owner.Center, b = owner.Top + new Vector2(0f, 6f), c = Projectile.Center;
		bool standOk = !Collision.SolidCollision(c - new Vector2(4f), 8, 8);
		foreach (var f in seeFrac)
		{
			Vector2 t = n.position + new Vector2(n.width * f.X, n.height * f.Y);
			if (Collision.CanHitLine(a, 1, 1, t, 1, 1) || Collision.CanHitLine(b, 1, 1, t, 1, 1)) return true;
			if (standOk && Collision.CanHitLine(c, 1, 1, t, 1, 1)) return true;
		}
		return false;
	}

	bool InRange(Player owner, NPC n, float range) => Vector2.Distance(owner.Center, n.Center) <= range + n.width * 0.5f;

	NPC FindTarget(Player owner, float range)
	{
		if (owner.HasMinionAttackTargetNPC)
		{
			NPC n = Main.npc[owner.MinionAttackTargetNPC];
			if (Valid(n) && InRange(owner, n, range) && Sees(owner, n)) return n;
		}
		if (curTarget != null && Valid(curTarget) && InRange(owner, curTarget, range) && Sees(owner, curTarget)) return curTarget;
		NPC best = null; float bd = float.MaxValue;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!Valid(n) || !InRange(owner, n, range)) continue;
			float d = Vector2.Distance(owner.Center, n.Center);
			if (d < bd - 8f && Sees(owner, n)) { bd = d; best = n; }
		}
		return best;
	}

	Vector2 BackExtra(Player owner) => new(-owner.direction * Kit.SpawnBackExtra, -4f * Math.Sign(Kit.SpawnBackExtra));

	Vector2 IdleSpot(Player owner) => owner.Center + new Vector2(-owner.direction * Kit.IdleBack, -14f + (float)Math.Sin(tickCount * 0.06f) * 4f);

	void MoveSoft(Vector2 spot, float lerp)
	{
		Vector2 d = spot - Projectile.Center;
		if (d.Length() > 1600f) Projectile.Center = spot;
		else Projectile.Center += d * lerp;
	}

	void MoveFast(Vector2 spot)
	{
		Vector2 d = (spot - Projectile.Center) * 0.28f;
		if (d.Length() > 30f) d = Vector2.Normalize(d) * 30f;
		Projectile.Center += d;
	}

	void DoTeleport(Player owner)
	{
		if (Projectile.owner != Main.myPlayer) { Projectile.Center = IdleSpot(owner); Play(Kit.SndTeleport, Kit.VolTeleport); return; }
		Vector2 dest = Vector2.Zero;
		bool ok = false;
		Vector2 to = TeleportPoint(owner);
		Vector2 back = owner.Center - to;
		float len = back.Length();
		Vector2 step = len > 1f ? back / len * 12f : Vector2.Zero;
		int steps = len > 1f ? (int)(len / 12f) : 0;
		for (int k = 0; k <= steps && !ok; k++)
		{
			Vector2 want = to + step * k - new Vector2(owner.width / 2f, owner.height / 2f);
			for (int i = 0; i <= 6; i++)
			{
				Vector2 d = want + new Vector2(0f, -i * 8f);
				if (!Collision.SolidCollision(d, owner.width, owner.height)) { dest = d; ok = true; break; }
			}
		}
		if (!ok) { owner.GetModPlayer<StandPlayer>().Deny(1); return; }
		for (int i = 0; i < 18; i++) Dust.NewDust(owner.position, owner.width, owner.height, DustID.GoldCoin, 0f, 0f, 120, default, 1.2f);
		owner.Teleport(dest, 1);
		Net.SyncTeleport(owner);
		owner.fallStart = (int)(owner.position.Y / 16f);
		Projectile.Center = IdleSpot(owner);
		for (int i = 0; i < 18; i++) Dust.NewDust(owner.position, owner.width, owner.height, DustID.GoldCoin, 0f, 0f, 120, default, 1.2f);
		Play(Kit.SndTeleport, Kit.VolTeleport);
	}

	Vector2 TeleportPoint(Player owner)
	{
		Vector2 d = Main.MouseWorld - owner.Center;
		float reach = CutReach(owner.GetModPlayer<StandPlayer>().Level);
		if (d.Length() > reach) d = Vector2.Normalize(d) * reach;
		return owner.Center + d;
	}

	float rangeAlpha, rangeR;
	bool tpAim;
	void RangeTick(Player owner, StandPlayer sp, int lvl)
	{
		if (Projectile.owner != Main.myPlayer || Main.dedServ) return;
		float r = 0f;
		if (Kit.HasTeleport && (tp.Busy || tpAim)) r = CutReach(lvl);
		else if (Kit.HasCut && (cut == CutPhase.Start || cut == CutPhase.Hold)) r = CutReach(lvl);
		else if (Kit.Magi && MrCharging) r = CrossReach(lvl);
		else if (Kit.Chariot && sc == ScPhase.DashPrep) r = ChariotDashDistance(lvl);
		if (r > 0f) { rangeR = r; rangeAlpha = Math.Min(1f, rangeAlpha + 0.25f); }
		else rangeAlpha = Math.Max(0f, rangeAlpha - 0.06f);
	}

	void DrawRangeIndicator()
	{
		if (Projectile.owner != Main.myPlayer || rangeAlpha <= 0.01f) return;
		Player o = Main.player[Projectile.owner];
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		Rectangle one = new(0, 0, 1, 1);
		Vector2 c = o.Center - Main.screenPosition;
		float a = rangeAlpha * rangeAlpha * (3f - 2f * rangeAlpha);
		float r = rangeR * (0.9f + 0.1f * a);
		float time = Main.GlobalTimeWrappedHourly;
		Color col = Kit.AuraColor;
		int seg = Math.Clamp((int)(r / 9f), 48, 180);
		float segLen = MathHelper.TwoPi * r / seg;
		float spin = time * 0.35f;
		for (int i = 0; i < seg; i++)
		{
			float ang = spin + i * MathHelper.TwoPi / seg;
			Vector2 p = c + ang.ToRotationVector2() * r;
			Color g = col * (0.07f * a); g.A = 0;
			Main.EntitySpriteDraw(px, p, one, g, ang + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(segLen + 1f, 7f), SpriteEffects.None, 0);
			if ((i / 3) % 2 != 0) continue;
			Color k = Color.Lerp(col, Color.White, 0.35f) * (0.28f * a); k.A = 0;
			Main.EntitySpriteDraw(px, p, one, k, ang + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(segLen + 1f, 2f), SpriteEffects.None, 0);
		}
		for (int k = 0; k < 6; k++)
		{
			float ang = -time * 0.9f + k * MathHelper.TwoPi / 6f;
			Vector2 p = c + ang.ToRotationVector2() * r;
			Color s = Color.Lerp(col, Color.White, 0.5f) * (0.4f * a); s.A = 0;
			Main.EntitySpriteDraw(px, p, one, s, ang, new Vector2(0.5f, 0.5f), new Vector2(10f, 3f), SpriteEffects.None, 0);
			Main.EntitySpriteDraw(px, p, one, s, ang + MathHelper.PiOver2, new Vector2(0.5f, 0.5f), new Vector2(10f, 3f), SpriteEffects.None, 0);
		}
		float w = (time * 0.8f) % 1f;
		Color wc = col * (0.06f * a * (1f - w)); wc.A = 0;
		const int ws = 64;
		for (int i = 0; i < ws; i++)
		{
			float ang = i * MathHelper.TwoPi / ws;
			Main.EntitySpriteDraw(px, c + ang.ToRotationVector2() * r * w, one, wc, ang + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(MathHelper.TwoPi * r * w / ws + 1f, 3f), SpriteEffects.None, 0);
		}
		Vector2? dest = null;
		if (Kit.HasTeleport && (tp.Busy || tpAim)) dest = TeleportPoint(o);
		else if (Kit.Chariot && sc == ScPhase.DashPrep) dest = o.Center + dashVec * rangeR;
		if (dest.HasValue)
		{
			Vector2 d = dest.Value - Main.screenPosition;
			float pr = 14f + 3f * (float)Math.Sin(time * 10f);
			Color m = Color.Lerp(col, Color.White, 0.5f) * (0.6f * a); m.A = 0;
			for (int k = 0; k < 4; k++)
			{
				float ang = time * 3f + k * MathHelper.PiOver2;
				Vector2 at = d + ang.ToRotationVector2() * pr;
				Main.EntitySpriteDraw(px, at, one, m, ang + MathHelper.Pi * 0.75f, new Vector2(0f, 0.5f), new Vector2(9f, 2.5f), SpriteEffects.None, 0);
				Main.EntitySpriteDraw(px, at, one, m, ang - MathHelper.Pi * 0.75f, new Vector2(0f, 0.5f), new Vector2(9f, 2.5f), SpriteEffects.None, 0);
			}
		}
	}

	void ThrowKnives()
	{
		if (Projectile.owner != Main.myPlayer) return;
		Player owner = Main.player[Projectile.owner];
		int lv = owner.GetModPlayer<StandPlayer>().Level;
		int rings = StandLevels.KnifeRings(lv), n = StandLevels.KnivesPerRing;
		int pen = (int)(StandLevels.ArmorPen(lv) * Kit.RushArmorPen);
		NPC aim = FindTarget(owner, StandLevels.RangeTiles(lv, Kit.MaxRangeTiles, Kit.MinRangeTiles) * 16f);
		float baseAng = aim != null ? (aim.Center - Projectile.Center).ToRotation() : Main.rand.NextFloat(MathHelper.TwoPi);
		float step = MathHelper.TwoPi / n;
		int type = ModContent.ProjectileType<KnifeProjectile>();
		for (int r = 0; r < rings; r++)
		{
			int dmg = punchDmg;
			for (int i = 0; i < n; i++)
			{
				float a = aim != null
					? baseAng + ((i + (r % 2) * 0.5f) / (n - 0.5f) - 0.5f) * StandLevels.KnifeFanSpread
					: baseAng + i * step + r * step * 0.25f;
				Vector2 dir = a.ToRotationVector2();
				int id = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + dir * 26f, dir * 14f, type, dmg, 3f, Projectile.owner, 0f, r);
				if (id >= 0 && id < Main.maxProjectiles) Main.projectile[id].ArmorPenetration = pen;
			}
		}
	}

	void Impact(float pitch, float vol)
	{
		if (Main.dedServ) return;
		float v = vol * StandSounds.Regional(Projectile.Center);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Volume = v, Pitch = pitch, PitchVariance = 0.12f, MaxInstances = 8, SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest }, null);
	}

	void Slash(bool rush)
	{
		if (Main.dedServ) return;
		float v = (rush ? 0.16f : 0.26f) * StandSounds.Regional(Projectile.Center);
		if (v > 0.01f) SoundEngine.PlaySound(SoundID.Item71 with { Volume = v, Pitch = rush ? 0.75f : 0.55f, PitchVariance = 0.12f, MaxInstances = 6, SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest }, null);
	}

	void Play(string path, float volume, bool global = false)
	{
		if (path == null || Main.dedServ) return;
		var style = new SoundStyle(path) { Volume = volume };
		StandSounds.Play(style, Projectile.Center);
	}

	SlotId tickSlot = SlotId.Invalid;
	void PlayTick()
	{
		if (Kit.SndTick == null || Main.dedServ) return;
		tickSlot = StandSounds.Play(new SoundStyle(Kit.SndTick) { Volume = Kit.VolTick });
	}
	void StopTick()
	{
		if (Main.dedServ || !tickSlot.IsValid) return;
		if (SoundEngine.TryGetActiveSound(tickSlot, out var snd)) snd.Stop();
		tickSlot = SlotId.Invalid;
	}

	void PlayIf(Sheet s, bool reverse = false, int limit = -1) { if (!anim.Is(s, reverse, limit)) anim.Play(s, reverse, limit); }
	void PlayOnce(Sheet s) { if (!anim.Is(s)) anim.Play(s); }
	void HoldLast(Sheet s) { if (anim.Sheet != s || !anim.Finished || anim.Reverse) anim.Hold(s, s.Frames - 1); }

	public override bool CanHitPvp(Player target) => false;

	public override bool? CanDamage() => !Kit.Ranged && hitActive > 0 ? null : false;

	public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
	{
		if (hitActive <= 0) return false;
		int w = cycle.Barrage ? 120 : 96, h = cycle.Barrage ? 100 : 84;
		float reach = 44f;
		if (finStep >= 0 && Kit.Finisher != null) { bool heavy = Kit.Finisher[finStep].Heavy; w = heavy ? 150 : 124; h = heavy ? 124 : 104; reach = heavy ? 52f : 46f; }
		if (Kit.Chariot) { w = scRush ? 136 : 124; h = scRush ? 80 : 64; reach = 64f; }
		if (finStep >= 0 && Kit.Finisher != null && Kit.Finisher[finStep].Box is float[] b)
		{
			float sx = facingRight ? 1f : -1f;
			float x1 = Projectile.Center.X + sx * b[0], x2 = Projectile.Center.X + sx * b[1];
			var r = new Rectangle((int)Math.Min(x1, x2), (int)(Projectile.Center.Y + b[2]), (int)Math.Abs(x2 - x1), (int)(b[3] - b[2]));
			return r.Intersects(targetHitbox);
		}
		Vector2 c = Projectile.Center + (Kit.Chariot ? new Vector2(facingRight ? 1f : -1f, 0f) : AtkDir) * reach;
		return new Rectangle((int)(c.X - w / 2f), (int)(c.Y - h / 2f), w, h).Intersects(targetHitbox);
	}

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => StandFlask.OnSummonProjHit(Projectile, target);

	public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
	{
		Player o = Main.player[Projectile.owner];
		modifiers.HitDirectionOverride = target.Center.X >= o.Center.X ? 1 : -1;
		if (cycle.Barrage || scRush || (inCombat && finStep >= 0)) modifiers.ArmorPenetration += (int)(StandLevels.ArmorPen(Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level) * Kit.RushArmorPen);
	}

	void DrawCutMarker()
	{
		if (Projectile.owner != Main.myPlayer || (cut != CutPhase.Start && cut != CutPhase.Hold) || cutTarget == null || !Valid(cutTarget)) return;
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		Vector2 c = cutTarget.Center - Main.screenPosition;
		float pulse = 1f + 0.08f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 10f);
		float r = (Math.Max(cutTarget.width, cutTarget.height) * 0.5f + 14f) * pulse;
		float rot = Main.GlobalTimeWrappedHourly * 1.6f;
		Color col = Kit.AuraColor * 0.9f; col.A = 40;
		for (int k = 0; k < 4; k++)
		{
			float a = rot + k * MathHelper.PiOver2;
			Vector2 corner = c + a.ToRotationVector2() * r;
			for (int s2 = -1; s2 <= 1; s2 += 2)
			{
				float la = a + MathHelper.Pi + s2 * 0.55f;
				Main.EntitySpriteDraw(px, corner, new Rectangle(0, 0, 1, 1), col, la, new Vector2(0f, 0.5f), new Vector2(12f, 3f), SpriteEffects.None, 0);
			}
		}
	}

	void DrawFrame(Vector2 pos, Color color, SpriteEffects fx)
	{
		Texture2D tex = Tex(anim.Sheet.Path);
		if (tex == null) return;
		int fh = tex.Height / anim.Sheet.Frames;
		Rectangle src = new(0, Math.Max(0, Math.Min(anim.Sheet.Frames - 1, anim.Frame)) * fh, tex.Width, fh);
		int fr0 = Math.Max(0, Math.Min(anim.Sheet.Frames - 1, anim.Frame));
		Vector2 off = new Vector2(anim.Sheet.OffXAt(fr0) * (fx == SpriteEffects.FlipHorizontally ? -1f : 1f), anim.Sheet.OffYAt(fr0)).RotatedBy(drawRot);
		int next = anim.Reverse ? anim.Frame - 1 : anim.Frame + 1;
		if (anim.Sheet.Crossfade && !anim.Finished && next >= 0 && next < anim.Sheet.Frames)
		{
			float p = anim.Progress;
			p = p * p * (3f - 2f * p);
			Main.EntitySpriteDraw(tex, pos + off - Main.screenPosition, src, color * (1f - p), drawRot, new Vector2(tex.Width / 2f, fh / 2f), anim.Sheet.Scale, fx, 0);
			Rectangle src2 = new(0, next * fh, tex.Width, fh);
			Main.EntitySpriteDraw(tex, pos + off - Main.screenPosition, src2, color * p, drawRot, new Vector2(tex.Width / 2f, fh / 2f), anim.Sheet.Scale, fx, 0);
			return;
		}
		Main.EntitySpriteDraw(tex, pos + off - Main.screenPosition, src, color, drawRot, new Vector2(tex.Width / 2f, fh / 2f), anim.Sheet.Scale, fx, 0);
	}

	public override bool PreDraw(ref Color lightColor)
	{
		if (anim.Sheet == null) return false;
		var osp = Main.player[Projectile.owner].GetModPlayer<StandPlayer>();
		float ghost = 1f;
		if (osp.Skipping) ghost = StandPlayer.SkipAlpha;
		SpriteEffects fx = facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
		if (presence > 0.01f)
		{
			float off = 4f * (float)Math.Sin(tickCount * 0.07f);
			Color ac = Kit.AuraColor * (0.5f * presence * ghost); ac.A = 0;
			for (int i = 0; i < 4; i++) DrawFrame(Projectile.Center + new Vector2(off, 0f).RotatedBy(MathHelper.PiOver2 * i), ac, fx);
		}
		if (!Kit.Ranged) DrawChariotBehind();
		if (chargeGlow > 0.02f)
		{
			float pulse = 0.5f + 0.5f * (float)Math.Sin(tickCount * 0.25f);
			Color cg = Kit.Tint * (chargeGlow * (0.35f + 0.25f * pulse)); cg.A = 0;
			float spread = 3f + 5f * chargeGlow;
			for (int i = 0; i < 6; i++)
				DrawFrame(Projectile.Center + new Vector2(spread, 0f).RotatedBy(MathHelper.TwoPi * i / 6f + tickCount * 0.05f), cg, fx);
		}
		DrawFrame(Projectile.Center, (osp.Skipping ? StandPlayer.SkipTint : Color.White) * ((Kit.FadeSpawn ? presence : 1f) * ghost), fx);
		return false;
	}

	public override void PostDraw(Color lightColor)
	{
		DrawRangeIndicator();
		DrawCutMarker();
		if (Kit.Magi) DrawMagiMarker();
		if (Kit.WeaponFinisher) DrawWorldClock();
		if (!Kit.Ranged) DrawStreaks();
		if (fists.Count == 0) return;
		float ang = rushDir.ToRotation();
		bool left = rushDir.X < 0f;
		float rot = left ? ang - MathHelper.Pi : ang;
		SpriteEffects fx = left ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
		Vector2 basePos = Projectile.Center + rushDir * 50f;
		foreach (Fist f in fists)
		{
			Texture2D tex = Tex(f.Alt ? Kit.FistBack : Kit.FistFront);
			if (tex == null) continue;
			int hh = tex.Height / 2;
			Rectangle src = new(0, f.Flip ? hh : 0, tex.Width, hh);
			Vector2 pos = basePos + new Vector2(f.X, f.Y).RotatedBy(ang);
			Color glow = Kit.AuraColor * (0.55f * f.Opacity); glow.A = 0;
			Main.EntitySpriteDraw(tex, pos - Main.screenPosition, src, glow, rot, new Vector2(tex.Width / 2f, hh / 2f), 1.35f * f.Scale, fx, 0);
			Main.EntitySpriteDraw(tex, pos - Main.screenPosition, src, Color.White * f.Opacity, rot, new Vector2(tex.Width / 2f, hh / 2f), f.Scale, fx, 0);
		}
	}
}
