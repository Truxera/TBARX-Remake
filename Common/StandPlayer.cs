using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Terraria.UI;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using TBARX.Content;

namespace TBARX.Common;

public enum StandId { None = 0, StarPlatinum = 1, TheWorld = 2, KingCrimson = 3, HierophantGreen = 4, SilverChariot = 5, MagiciansRed = 6 }

public enum StandDmg { Melee = 0, Summon = 1, Rogue = 2, Ranged = 3, Magic = 4 }

public class StandPlayer : ModPlayer
{
	public StandId Stand;
	public bool Summoned;
	public int LevelOverride = -1;
	public int RemoteLevel = -1;
	public HashSet<string> Kills = new();
	public HashSet<StandId> Discovered = new();
	public Dictionary<StandId, StandDmg> DmgChoice = new();

	public static StandDmg[] DmgOptions(StandId id) => id switch
	{
		StandId.TheWorld => new[] { StandDmg.Melee, StandDmg.Summon },
		StandId.HierophantGreen => new[] { StandDmg.Ranged },
		StandId.MagiciansRed => new[] { StandDmg.Magic },
		StandId.KingCrimson or StandId.SilverChariot => StandLevels.Calamity && RogueClass != null ? new[] { StandDmg.Melee, StandDmg.Rogue } : new[] { StandDmg.Melee },
		_ => new[] { StandDmg.Melee }
	};
	public StandDmg DmgFor(StandId id)
	{
		var opts = DmgOptions(id);
		return DmgChoice.TryGetValue(id, out var d) && Array.IndexOf(opts, d) >= 0 ? d : opts[0];
	}
	public DamageClass DmgClassFor(StandId id) => ClassOf(DmgFor(id));
	static DamageClass rogue; static bool rogueLooked;
	public static DamageClass RogueClass
	{
		get
		{
			if (!rogueLooked) { rogueLooked = true; if (ModContent.TryFind<DamageClass>("CalamityMod", "RogueDamageClass", out var dc)) rogue = dc; }
			return rogue;
		}
	}
	public static DamageClass ClassOf(StandDmg d) => d switch
	{
		StandDmg.Summon => DamageClass.Summon,
		StandDmg.Ranged => DamageClass.Ranged,
		StandDmg.Magic => DamageClass.Magic,
		StandDmg.Rogue => RogueClass ?? DamageClass.Throwing,
		_ => DamageClass.Melee
	};
	public int TsCooldown, TpCooldown, BlockCooldown;
	public int TsCooldownMax = 1, TpCooldownMax = 1, BlockCooldownMax = 1;
	public int DenyFlash1, DenyFlash2;
	public float BarFill = -1f, BarShown, BarAlpha;
	public Color BarColor = Color.White;
	public bool Skill1Held, Skill2Held;
	public int BlockArmorWanted;
	public bool LockPlayer;
	public bool NoInteract;
	public float AuraAlpha;
	public Color AuraColor = new Color(255, 0, 255);

	public int SkipTicks, SkipTotal;
	public Vector2 SkipVanish;
	public bool Skipping => IsLocal ? SkipTicks > 0 : NetSkipping;

	public int EpitaphCd, EpitaphCdMax = 1;
	public bool EpitaphReady => Stand == StandId.KingCrimson && Summoned && !Player.dead && (IsLocal ? EpitaphCd <= 0 : NetEpitaph);

	public bool IsLocal => Main.netMode == Terraria.ID.NetmodeID.SinglePlayer || Player.whoAmI == Main.myPlayer;
	public int NetLevel;
	public bool NetSkipping, NetEpitaph;

	public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
	{
		var p = Net.Packet(Msg.PlayerSync);
		p.Write((byte)Player.whoAmI);
		WriteSync(p);
		p.Send(toWho, fromWho);
	}

	void WriteSync(System.IO.BinaryWriter w)
	{
		w.Write((byte)Stand); w.Write(Summoned); w.Write((byte)Level);
		w.Write(Skill1Held); w.Write(Skill2Held);
		w.Write(Skipping); w.Write(EpitaphReady);
	}

	public void ReadSync(System.IO.BinaryReader r)
	{
		Stand = (StandId)r.ReadByte(); Summoned = r.ReadBoolean(); NetLevel = r.ReadByte();
		Skill1Held = r.ReadBoolean(); Skill2Held = r.ReadBoolean();
		bool wasEp = NetEpitaph;
		NetSkipping = r.ReadBoolean(); NetEpitaph = r.ReadBoolean();
		if (wasEp && !NetEpitaph && Summoned && Stand == StandId.KingCrimson && !NetSkipping && !Player.dead && !Main.dedServ && !IsLocal) EpitaphFx();
	}

	public override void CopyClientState(ModPlayer targetCopy)
	{
		var c = (StandPlayer)targetCopy;
		c.Stand = Stand; c.Summoned = Summoned; c.NetLevel = Level; c.Skill1Held = Skill1Held; c.Skill2Held = Skill2Held;
		c.NetSkipping = SkipTicks > 0; c.NetEpitaph = EpitaphReady;
	}

	public override void SendClientChanges(ModPlayer clientPlayer)
	{
		var c = (StandPlayer)clientPlayer;
		if (c.Stand != Stand || c.Summoned != Summoned || c.NetLevel != Level || c.Skill1Held != Skill1Held || c.Skill2Held != Skill2Held
			|| c.NetSkipping != (SkipTicks > 0) || c.NetEpitaph != EpitaphReady)
			SyncPlayer(-1, Main.myPlayer, false);
	}

	public override void OnEnterWorld() { ResetLocalState(); RemoteLevel = -1; }
	public override void PlayerConnect() { if (Net.Server) TimeStopSystem.SendState(Player.whoAmI); }

	public void RemotePress(int slot)
	{
		var st = GetStandMinion();
		if (st == null) return;
		if (slot == 1) st.Skill1Pressed(this, true);
		else if (slot == 2) st.Skill2Pressed(this, true);
	}

	public bool FrozenInTime => TimeStopSystem.Frozen && !TimeStopSystem.IsStopper(Player.whoAmI) && Player.active && !Player.dead;
	Vector2 frozenPos; bool wasFrozen;
	Player.HurtInfo frozenHurt; bool hasFrozenHurt;

	public void OnTimeResumed()
	{
		wasFrozen = false;
		if (!hasFrozenHurt || !IsLocal) { hasFrozenHurt = false; return; }
		hasFrozenHurt = false;
		var info = frozenHurt;
		info.Dodgeable = false;
		Player.Hurt(info);
	}

	public bool DevMode;
	public Dictionary<string, bool> DevOverride = new();
	public void DevToggle(string tag, bool currentlyDone) => DevOverride[tag] = !currentlyDone;

	public void ReceiveStand(StandId id, string from)
	{
		Stand = id; Summoned = false;
		if (id != StandId.None) Discovered.Add(id);
		if (!string.IsNullOrEmpty(from)) Main.NewText(Loc.T("Messages.GivenStand", StandName(id), from), 255, 230, 140);
		AwakenFx(Player, id);
		Net.SendAwaken(Player.whoAmI, id);
	}

	public static void AwakenFx(Player p, StandId id)
	{
		if (Main.dedServ || id == StandId.None) return;
		Color c = id switch
		{
			StandId.StarPlatinum => new Color(255, 0, 255),
			StandId.TheWorld => new Color(255, 215, 60),
			StandId.KingCrimson => new Color(235, 30, 70),
			StandId.HierophantGreen => new Color(60, 230, 120),
			StandId.SilverChariot => new Color(185, 205, 255),
			StandId.MagiciansRed => new Color(255, 110, 30),
			_ => Color.White
		};
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.Item29 with { Volume = 0.8f, Pitch = -0.2f }, p.Center);
		for (int ring = 0; ring < 2; ring++)
		{
			float speed = ring == 0 ? 7f : 3.8f;
			for (int i = 0; i < 48; i++)
			{
				Vector2 dir = (i / 48f * MathHelper.TwoPi + ring * (MathHelper.Pi / 48f)).ToRotationVector2();
				Dust d = Dust.NewDustPerfect(p.Center + dir * 6f, Terraria.ID.DustID.FireworksRGB, dir * speed, 0, c, 1.4f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
		for (int i = 0; i < 24; i++)
		{
			Vector2 pos = p.Bottom + new Vector2(Main.rand.NextFloat(-16f, 16f), -Main.rand.NextFloat(4f, 40f));
			Dust d = Dust.NewDustPerfect(pos, Terraria.ID.DustID.FireworksRGB, new Vector2(0f, -Main.rand.NextFloat(1.5f, 3.5f)), 0, Color.Lerp(c, Color.White, Main.rand.NextFloat(0.5f)), 1.1f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		Lighting.AddLight(p.Center, c.ToVector3() * 2f);
		if (p.whoAmI == Main.myPlayer)
			Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(p.Center, Vector2.UnitY, 4f, 8f, 16, 1500f, "TBARX_Awaken"));
	}

	public void StartSkip(int ticks)
	{
		SkipTicks = SkipTotal = Math.Max(1, ticks);
		SkipVanish = Player.position;
	}

	public void EndSkip() { SkipTicks = 0; }

	bool[] checkCache = Array.Empty<bool>();
	uint checkTick = uint.MaxValue;
	public bool[] Checks()
	{
		var list = Progression.List;
		if (checkTick == Main.GameUpdateCount && checkCache.Length == list.Count && !Main.gameMenu) return checkCache;
		var c = new bool[list.Count];
		for (int i = 0; i < c.Length; i++)
		{
			try { c[i] = CmdPerm.Allowed && DevOverride.TryGetValue(list[i].Tag, out bool forced) ? forced : list[i].Done(this); }
			catch { c[i] = false; }
		}
		checkCache = c; checkTick = Main.GameUpdateCount;
		return c;
	}

	public int Level => !IsLocal ? NetLevel : RemoteLevel >= 0 ? StandLevels.Clamp(RemoteLevel) : LevelOverride >= 0 && CmdPerm.Allowed ? StandLevels.Clamp(LevelOverride) : StandLevels.Level(Checks());
	public bool[] RealChecks() => Checks();

	public override void SaveData(TagCompound tag)
	{
		tag["stand"] = (int)Stand;
		tag["kills"] = Kills.ToList();
		tag["discovered"] = Discovered.Select(d => (int)d).ToList();
		tag["dmgchoice"] = DmgChoice.SelectMany(kv => new[] { (int)kv.Key, (int)kv.Value }).ToList();
		tag["devTags"] = DevOverride.Keys.ToList();
		tag["devVals"] = DevOverride.Values.ToList();
	}

	public override void LoadData(TagCompound tag)
	{
		Stand = (StandId)tag.GetInt("stand");
		Kills = new HashSet<string>(tag.GetList<string>("kills"));
		Discovered = new HashSet<StandId>(tag.GetList<int>("discovered").Select(i => (StandId)i));
		if (Stand != StandId.None) Discovered.Add(Stand);
		DmgChoice.Clear();
		var dc = tag.GetList<int>("dmgchoice");
		for (int i = 0; i + 1 < dc.Count; i += 2) DmgChoice[(StandId)dc[i]] = (StandDmg)dc[i + 1];
		DevOverride.Clear();
		var dt = tag.GetList<string>("devTags"); var dv = tag.GetList<bool>("devVals");
		for (int i = 0; i < dt.Count && i < dv.Count; i++) DevOverride[dt[i]] = dv[i];
	}

	void ResetLocalState() { NoInteract = false; Summoned = false; TsCooldown = TpCooldown = BlockCooldown = EpitaphCd = 0; AuraAlpha = 0f; LockPlayer = false; BarFill = -1f; BarAlpha = 0f; SkipTicks = 0; hasFrozenHurt = false; wasFrozen = false; }
	public override void Kill(double damage, int hitDirection, bool pvp, Terraria.DataStructures.PlayerDeathReason damageSource)
	{
		TsCooldown = TpCooldown = BlockCooldown = EpitaphCd = 0;
		DenyFlash1 = DenyFlash2 = 0;
		regens.Clear();
	}

	public override void UpdateDead() { Summoned = false; BlockArmorWanted = 0; LockPlayer = false; AuraAlpha = 0f; SkipTicks = 0; }

	public void SetTsCooldown(float seconds) { TsCooldown = TsCooldownMax = Math.Max(1, StandLevels.Ticks(StandLevels.Cooldown(seconds))); }
	public void SetTpCooldown(float seconds) { TpCooldown = TpCooldownMax = Math.Max(1, StandLevels.Ticks(StandLevels.Cooldown(seconds))); }
	public void SetBlockCooldown(float seconds) { BlockCooldown = BlockCooldownMax = Math.Max(1, StandLevels.Ticks(StandLevels.Cooldown(seconds))); }

	public void Deny(int slot)
	{
		if (Player.whoAmI != Main.myPlayer) return;
		if (slot == 1) DenyFlash1 = 24; else DenyFlash2 = 24;
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick with { Volume = 0.6f, Pitch = -0.4f });
	}

	public override void SetControls()
	{
		if (FrozenInTime)
		{
			Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = false;
			Player.controlJump = Player.controlUseItem = Player.controlUseTile = Player.controlThrow = false;
			Player.controlHook = Player.controlMount = Player.controlQuickHeal = Player.controlQuickMana = false;
			return;
		}
		if (Skipping || NoInteract)
		{
			Player.controlUseItem = Player.controlUseTile = Player.controlThrow = false;
		}
		if (!LockPlayer) return;
		Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = false;
		Player.controlJump = Player.controlUseItem = Player.controlUseTile = Player.controlThrow = false;
		Player.controlHook = Player.controlMount = false;
	}

	public override void PreUpdateMovement()
	{
		if (LockPlayer) Player.velocity = Vector2.Zero;
		if (FrozenInTime)
		{
			if (!wasFrozen) { wasFrozen = true; frozenPos = Player.position; }
			Player.velocity = Vector2.Zero;
		}
		else wasFrozen = false;
	}

	public override void PostUpdateEquips()
	{
		if (BlockArmorWanted > 0) Player.statDefense += BlockArmorWanted;
		if (HgFlightActive) ApplyHgFlightTime();
		if (StandLevels.Calamity && ToughActive) Player.endurance += StandLevels.ToughDR(Level);
		if (ToughActive) Player.GetCritChance(DamageClass.Melee) += StandLevels.SpPrecisionCrit(Level);
		if (Skipping) Player.aggro -= 100000;
		if (DashInvuln > 0) { Player.noFallDmg = true; Player.lavaImmune = true; Player.fireWalk = true; }
	}

	public int DashInvuln;

	public override void PostUpdate()
	{
		if (IsLocal) GetStandMinion()?.TryPendingJoin(this);
		bool frozen = FrozenInTime;
		if (DashInvuln > 0 && !frozen) DashInvuln--;
		GetStandMinion()?.FreezeSounds(frozen);
		if (FrozenInTime && wasFrozen && IsLocal) { Player.position = frozenPos; Player.velocity = Vector2.Zero; Player.fallStart = (int)(Player.position.Y / 16f); }
		if (!frozen) TickUndyingBlood();
		if (Skipping)
		{
			Player.immune = true;
			Player.immuneNoBlink = true;
			Player.immuneTime = Math.Max(Player.immuneTime, 2);
		}
		if (AuraAlpha <= 0.01f || Player.dead || Stand == StandId.None || Skipping) return;
		Vector3 light = Vector3.Lerp(Vector3.One, AuraColor.ToVector3(), 0.4f) * (0.55f * AuraAlpha);
		Lighting.AddLight(Player.Center, light);
	}

	void EpitaphFx()
	{
		if (Main.dedServ) return;
		{
			Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.Item8 with { Volume = 0.6f, Pitch = -0.3f }, Player.Center);
			for (int i = 0; i < 24; i++)
			{
				Dust d = Dust.NewDustPerfect(Player.Center + Main.rand.NextVector2Circular(14f, 22f), Terraria.ID.DustID.FireworksRGB, Main.rand.NextVector2CircularEdge(4f, 4f), 0, Color.Lerp(new Color(235, 30, 70), Color.White, Main.rand.NextFloat(0.4f)), 1.1f); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			if (Player.whoAmI == Main.myPlayer) TimeSkipFx.CutFlash();
		}
	}

	public override bool FreeDodge(Player.HurtInfo info)
	{
		if (DashInvuln > 0) return true;
		if (FrozenInTime)
		{
			if (hasFrozenHurt) { frozenHurt.Damage += info.Damage; if (info.Damage > 0) frozenHurt.HitDirection = info.HitDirection; }
			else { frozenHurt = info; hasFrozenHurt = true; }
			Player.immune = true; Player.immuneNoBlink = true; Player.immuneTime = Math.Max(Player.immuneTime, 12);
			return true;
		}
		if (IsLocal && !info.PvP && Stand == StandId.SilverChariot && GetStandMinion() is StandMinion scm && scm.TryParry(info)) return true;
		if (!EpitaphReady || Skipping) return false;
		if (info.Damage < Player.statLifeMax2 * StandLevels.EpitaphMinHitPct) return false;
		Player.immune = true;
		Player.immuneNoBlink = false;
		Player.immuneTime = Math.Max(Player.immuneTime, 60);
		EpitaphCd = EpitaphCdMax = Math.Max(1, StandLevels.Ticks(StandLevels.Cooldown(StandLevels.EpitaphCooldown(Level))));
		EpitaphFx();
		return true;
	}

	public bool ToughActive => Stand == StandId.StarPlatinum && Summoned && !Player.dead && AuraAlpha > 0.01f;
	public override void ModifyHurt(ref Player.HurtModifiers modifiers)
	{
		if (StandLevels.Calamity || !ToughActive || modifiers.PvP) return;
		modifiers.FinalDamage *= 1f - StandLevels.ToughDR(Level);
	}

	sealed class Regen { public int Total, Tick, Healed; }
	readonly List<Regen> regens = new();
	public bool UndyingBloodActive => Stand == StandId.TheWorld && Summoned && !Player.dead && AuraAlpha > 0.01f;

	public override void OnHitByNPC(NPC npc, Player.HurtInfo hurtInfo)
	{
		if (!IsLocal || FrozenInTime || hurtInfo.PvP) return;
		GetStandMinion()?.TryBlockCounter(npc.whoAmI);
	}

	public override void OnHurt(Player.HurtInfo info)
	{
		if (!UndyingBloodActive || info.Damage <= 0 || info.PvP) return;
		int total = (int)Math.Round(info.Damage * StandLevels.UndyingBloodPct(Level));
		if (total > 0) regens.Add(new Regen { Total = total });
	}

	void TickUndyingBlood()
	{
		if (regens.Count == 0) return;
		if (Player.dead) { regens.Clear(); return; }
		int secs = Math.Max(1, StandLevels.UndyingBloodTicks / 60);
		int heal = 0;
		for (int i = regens.Count - 1; i >= 0; i--)
		{
			Regen r = regens[i];
			r.Tick++;
			if (r.Tick % 60 == 0)
			{
				int sec = Math.Min(r.Tick / 60, secs);
				int target = sec >= secs ? r.Total : (int)(r.Total * StandLevels.UndyingBloodCum(sec) + 1e-4f);
				heal += Math.Max(0, target - r.Healed);
				r.Healed = Math.Max(r.Healed, target);
			}
			if (r.Tick >= secs * 60) regens.RemoveAt(i);
		}
		if (heal > 0)
		{
			int before = Player.statLife;
			Player.statLife = Math.Min(Player.statLifeMax2, Player.statLife + heal);
			int done = Player.statLife - before;
			if (done > 0 && Player.whoAmI == Main.myPlayer) Player.HealEffect(done, true);
		}
		if (!Main.dedServ && Main.rand.NextBool(5))
		{
			Dust d = Dust.NewDustPerfect(Player.Center + Main.rand.NextVector2Circular(12f, 20f), Terraria.ID.DustID.FireworksRGB, new Vector2(0f, -1.2f), 0, Color.Lerp(new Color(255, 215, 80), new Color(200, 30, 50), Main.rand.NextFloat()), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public bool ChariotSpeedActive => Stand == StandId.SilverChariot && Summoned && !Player.dead && AuraAlpha > 0.01f;
	public override void PostUpdateRunSpeeds()
	{
		if (!ChariotSpeedActive || Player.mount.Active) return;
		float s = 1f + StandLevels.ChariotSpeed(Level), a = 1f + StandLevels.ChariotAccel(Level);
		Player.maxRunSpeed *= s;
		Player.accRunSpeed *= s;
		Player.runAcceleration *= a;
		Player.runSlowdown *= a;
	}

	public bool HgFlightActive => Stand == StandId.HierophantGreen && Summoned && !Player.dead && AuraAlpha > 0.01f;
	static System.Reflection.FieldInfo calFlightField;
	static ModPlayer calPlayerTemplate;
	static bool calFlightLooked;

	void ApplyHgFlightTime()
	{
		if (StandLevels.Calamity)
		{
			if (!calFlightLooked)
			{
				calFlightLooked = true;
				if (ModContent.TryFind<ModPlayer>("CalamityMod", "CalamityPlayer", out var t))
				{
					calPlayerTemplate = t;
					calFlightField = t.GetType().GetField("externalFlightTimeMultBoost", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
				}
				if (calFlightField == null) Mod.Logger.Warn("Calamity: externalFlightTimeMultBoost not found, using the vanilla flight time bonus");
			}
			if (calFlightField != null && calPlayerTemplate != null)
			{
				var cp = Player.ModPlayers[calPlayerTemplate.Index];
				calFlightField.SetValue(cp, (float)calFlightField.GetValue(cp) + StandLevels.HgFlightTimeBoost(Level));
				return;
			}
		}
		if (Player.wingTimeMax > 0) Player.wingTimeMax = (int)Math.Round(Player.wingTimeMax * (1f + StandLevels.HgFlightTimeBoost(Level)));
	}

	public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) => !Skipping && DashInvuln <= 0;
	public override bool CanBeHitByProjectile(Projectile proj) => !Skipping && DashInvuln <= 0;
	public override bool? CanHitNPCWithItem(Item item, NPC target) => Skipping ? false : null;
	public override bool? CanHitNPCWithProj(Projectile proj, NPC target) => Skipping ? false : null;
	public override bool CanHitPvp(Item item, Player target) => !Skipping;
	public override bool CanHitPvpWithProj(Projectile proj, Player target) => !Skipping;

	public static readonly Color SkipTint = new(255, 160, 170);
	public const float SkipAlpha = 0.45f;
	static Color G(Color c) => c.MultiplyRGBA(SkipTint) * SkipAlpha;
	static Color Lit(Color lit, Color real, float k) { Color c = Color.Lerp(lit, real, k); c.A = lit.A; return c; }
	void Glow(ref PlayerDrawSet d)
	{
		if (AuraAlpha <= 0.01f || Stand == StandId.None || d.shadow > 0f || Main.gameMenu) return;
		float k = 0.85f * AuraAlpha;
		Player p = d.drawPlayer;
		float fade = d.colorHead.A / 255f;
		Color R(Color c) => c * fade;
		d.colorHair = Lit(d.colorHair, R(p.GetHairColor(false)), k);
		d.colorEyeWhites = Lit(d.colorEyeWhites, R(Color.White), k);
		d.colorEyes = Lit(d.colorEyes, R(p.eyeColor), k);
		d.colorHead = Lit(d.colorHead, R(p.skinColor), k);
		d.colorBodySkin = Lit(d.colorBodySkin, R(p.skinColor), k);
		d.colorLegs = Lit(d.colorLegs, R(p.skinColor), k);
		d.colorShirt = Lit(d.colorShirt, R(p.shirtColor), k);
		d.colorUnderShirt = Lit(d.colorUnderShirt, R(p.underShirtColor), k);
		d.colorPants = Lit(d.colorPants, R(p.pantsColor), k);
		d.colorShoes = Lit(d.colorShoes, R(p.shoeColor), k);
		Color armor(Color c) => Lit(c, new Color(255, 255, 255, (int)c.A) * (c.A / 255f), k);
		d.colorArmorHead = armor(d.colorArmorHead); d.colorArmorBody = armor(d.colorArmorBody); d.colorArmorLegs = armor(d.colorArmorLegs);
	}

	public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
	{
		Glow(ref drawInfo);
		if (!Skipping) return;
		drawInfo.colorHair = G(drawInfo.colorHair); drawInfo.colorEyeWhites = G(drawInfo.colorEyeWhites); drawInfo.colorEyes = G(drawInfo.colorEyes); drawInfo.colorHead = G(drawInfo.colorHead);
		drawInfo.colorBodySkin = G(drawInfo.colorBodySkin); drawInfo.colorLegs = G(drawInfo.colorLegs); drawInfo.colorShirt = G(drawInfo.colorShirt); drawInfo.colorUnderShirt = G(drawInfo.colorUnderShirt);
		drawInfo.colorPants = G(drawInfo.colorPants); drawInfo.colorShoes = G(drawInfo.colorShoes); drawInfo.colorArmorHead = G(drawInfo.colorArmorHead); drawInfo.colorArmorBody = G(drawInfo.colorArmorBody);
		drawInfo.colorArmorLegs = G(drawInfo.colorArmorLegs); drawInfo.headGlowColor = G(drawInfo.headGlowColor); drawInfo.bodyGlowColor = G(drawInfo.bodyGlowColor); drawInfo.armGlowColor = G(drawInfo.armGlowColor);
		drawInfo.legsGlowColor = G(drawInfo.legsGlowColor); drawInfo.colorMount = G(drawInfo.colorMount);
	}

	public override void PreUpdate()
	{
		if (Stand != StandId.None) Discovered.Add(Stand);
		if (TsCooldown > 0) TsCooldown--;
		if (BlockCooldown > 0) BlockCooldown--;
		if (TpCooldown > 0) TpCooldown--;
		if (DenyFlash1 > 0) DenyFlash1--;
		if (DenyFlash2 > 0) DenyFlash2--;
		if (SkipTicks > 0 && !FrozenInTime) SkipTicks--;
		if (EpitaphCd > 0 && Stand == StandId.KingCrimson) EpitaphCd--;
		if (EpitaphReady && Main.rand.NextBool(12) && !Main.dedServ)
		{
			Dust d = Dust.NewDustPerfect(Player.Top + new Vector2(Main.rand.NextFloat(-10f, 10f), -18f), Terraria.ID.DustID.FireworksRGB, new Vector2(0f, -0.6f), 0, new Color(235, 30, 70), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (BarFill >= 0f) { BarShown = BarFill; BarAlpha = Math.Min(1f, BarAlpha + 0.12f); }
		else BarAlpha = Math.Max(0f, BarAlpha - 0.12f);
		if (Summoned && Stand != StandId.None && Main.myPlayer == Player.whoAmI && GetStandProj() == null)
			SpawnStand();
		if (EpitaphCd > 0 && !IsLocal) EpitaphCd = 0;
		if (!Summoned) BlockArmorWanted = 0;
		if (GetStandProj() == null) { NoInteract = false; LockPlayer = false; BarFill = -1f; AuraAlpha = Math.Max(0f, AuraAlpha - 0.05f); }
	}

	public override void ProcessTriggers(TriggersSet triggersSet)
	{
		if (StandKeys.Summon == null) return;
		Skill1Held = StandKeys.Skill1.Current;
		Skill2Held = StandKeys.Skill2.Current;
		if (StandKeys.Archive != null && StandKeys.Archive.JustPressed) StandArchive.Toggle();
		var st = GetStandMinion();
		if (FrozenInTime)
		{
			if (st != null && StandKeys.Skill2.JustPressed && st.Skill2Pressed(this)) Net.SendSkillPress(Player.whoAmI, 2);
			return;
		}
		if (StandKeys.Summon.JustPressed) ToggleSummon();
		if (st == null) return;
		if (StandKeys.Skill1.JustPressed && st.Skill1Pressed(this)) Net.SendSkillPress(Player.whoAmI, 1);
		if (StandKeys.Skill2.JustPressed && st.Skill2Pressed(this)) Net.SendSkillPress(Player.whoAmI, 2);
	}

	public void ToggleSummon()
	{
		if (Stand == StandId.None)
		{
			Main.NewText(Loc.T("Messages.NoStand"), 255, 200, 120);
			return;
		}
		var cur = GetStandMinion();
		if (cur != null && (cur.IsTransitioning || Skipping)) return;
		Summoned = !Summoned;
		if (Summoned && GetStandProj() == null) SpawnStand();
	}

	int StandType() => Stand switch
	{
		StandId.StarPlatinum => ModContent.ProjectileType<StarPlatinumStand>(),
		StandId.TheWorld => ModContent.ProjectileType<TheWorldStand>(),
		StandId.KingCrimson => ModContent.ProjectileType<KingCrimsonStand>(),
		StandId.HierophantGreen => ModContent.ProjectileType<HierophantGreenStand>(),
		StandId.SilverChariot => ModContent.ProjectileType<SilverChariotStand>(),
		StandId.MagiciansRed => ModContent.ProjectileType<MagiciansRedStand>(),
		_ => -1
	};

	public void SpawnStand()
	{
		int type = StandType();
		if (type < 0 || Main.myPlayer != Player.whoAmI) return;
		Projectile.NewProjectile(Player.GetSource_Misc("TBARX:Stand"), Player.Center, Vector2.Zero, type, 0, 0f, Player.whoAmI);
	}

	public Projectile GetStandProj()
	{
		int type = StandType();
		if (type < 0) return null;
		for (int i = 0; i < Main.maxProjectiles; i++)
		{
			Projectile p = Main.projectile[i];
			if (p.active && p.owner == Player.whoAmI && p.type == type) return p;
		}
		return null;
	}

	public StandMinion GetStandMinion() => GetStandProj()?.ModProjectile as StandMinion;

	public static string StandName(StandId id) => Loc.StandName(id);
}

public class StandAuraLayer : PlayerDrawLayer
{
	public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.LastVanillaLayer);

	public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
	{
		var sp = drawInfo.drawPlayer.GetModPlayer<StandPlayer>();
		return sp.Stand != StandId.None && sp.AuraAlpha > 0.01f && !drawInfo.drawPlayer.dead;
	}

	static readonly List<DrawData> copies = new();

	protected override void Draw(ref PlayerDrawSet drawInfo)
	{
		var sp = drawInfo.drawPlayer.GetModPlayer<StandPlayer>();
		float vis = 1f - drawInfo.drawPlayer.immuneAlpha / 255f;
		if (vis <= 0.02f) return;
		float pulse = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 4f);
		float k = 0.75f * sp.AuraAlpha * vis * pulse * (1f - drawInfo.shadow);
		Color c = new Color((byte)Math.Min(255f, sp.AuraColor.R * k), (byte)Math.Min(255f, sp.AuraColor.G * k), (byte)Math.Min(255f, sp.AuraColor.B * k), (byte)0);
		float r = 2f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f);
		var src = drawInfo.DrawDataCache;
		copies.Clear();
		for (int j = 0; j < 4; j++)
		{
			Vector2 o = new Vector2(r, 0f).RotatedBy(MathHelper.PiOver4 + MathHelper.PiOver2 * j);
			for (int q = 0; q < src.Count; q++)
			{
				DrawData d = src[q];
				if (d.texture == null || d.color.A < 8) continue;
				float a = d.color.A / 255f;
				d.position += o; d.color = c * (a * a * a); d.shader = 0;
				copies.Add(d);
			}
		}
		drawInfo.DrawDataCache.InsertRange(0, copies);
	}
}

public class AbilityBarSystem : ModSystem
{
	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
		if (i < 0) i = layers.Count;
		layers.Insert(i, new LegacyGameInterfaceLayer("TBARX: Ability Bar", () => { DrawBars(Main.spriteBatch); return true; }, InterfaceScaleType.Game));
	}

	static Texture2D eyeTex, eyeGlowTex;

	static Texture2D MakeEye(bool glow)
	{
		int W = 24, H = 12;
		var tex = new Texture2D(Main.graphics.GraphicsDevice, W, H);
		var data = new Color[W * H];
		for (int y = 0; y < H; y++)
			for (int x = 0; x < W; x++)
			{
				float u = (x + 0.5f) / W * 2f - 1f;
				float v = (y + 0.5f) / H * 2f - 1f;
				float lid = 1f - u * u;
				float inside = lid - Math.Abs(v);
				Color c = Color.Transparent;
				if (glow)
				{
					float g = MathHelper.Clamp(1f - (Math.Abs(v) - lid + 0.35f) / 0.6f, 0f, 1f) * MathHelper.Clamp(1.2f - Math.Abs(u), 0f, 1f);
					c = new Color(g, g, g, g);
				}
				else if (inside > 0f)
				{
					float edge = MathHelper.Clamp(inside / 0.22f, 0f, 1f);
					float r = (float)Math.Sqrt(u * u * 1.6f + v * v);
					Color iris = Color.Lerp(new Color(255, 120, 140), new Color(170, 10, 45), MathHelper.Clamp(r, 0f, 1f));
					if (Math.Abs(u) < 0.1f && Math.Abs(v) < lid * 0.85f) iris = new Color(25, 0, 8);
					c = Color.Lerp(new Color(40, 0, 12), iris, edge);
					if (u > -0.55f && u < -0.3f && v > -0.55f && v < -0.2f) c = Color.Lerp(c, Color.White, 0.75f);
				}
				data[y * W + x] = c;
			}
		tex.SetData(data);
		return tex;
	}

	static void DrawEpitaphEyes(SpriteBatch sb, Texture2D px)
	{
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player p = Main.player[i];
			if (!p.active || p.dead) continue;
			var sp = p.GetModPlayer<StandPlayer>();
			if (!sp.EpitaphReady || sp.Skipping) continue;
			eyeTex ??= MakeEye(false);
			eyeGlowTex ??= MakeEye(true);
			float t = Main.GlobalTimeWrappedHourly + i;
			float pulse = 1f + 0.08f * (float)Math.Sin(t * 5f);
			float blinkPhase = t % 3.2f;
			float open = blinkPhase < 0.12f ? Math.Abs(blinkPhase - 0.06f) / 0.06f : 1f;
			float y = sp.BarAlpha > 0.01f ? -30f : -12f;
			Vector2 c = p.Top + new Vector2(0f, y + p.gfxOffY + 1.5f * (float)Math.Sin(t * 2.2f)) - Main.screenPosition;
			Vector2 org = new(12f, 6f);
			Color glow = new Color(235, 30, 70) * (0.55f + 0.2f * (float)Math.Sin(t * 5f)); glow.A = 0;
			sb.Draw(eyeGlowTex, c, null, glow, 0f, org, new Vector2(1.25f, 1.6f) * pulse, SpriteEffects.None, 0f);
			sb.Draw(eyeTex, c, null, Color.White, 0f, org, new Vector2(0.85f, 0.85f * open) * pulse, SpriteEffects.None, 0f);
		}
	}

	static void DrawBars(SpriteBatch sb)
	{
		Texture2D px = TextureAssets.MagicPixel.Value;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player p = Main.player[i];
			if (!p.active || p.dead) continue;
			var sp = p.GetModPlayer<StandPlayer>();
			if (sp.BarAlpha <= 0.01f) continue;
			float a = sp.BarAlpha, f = MathHelper.Clamp(sp.BarShown, 0f, 1f);
			Vector2 c = p.Top + new Vector2(0f, -22f + p.gfxOffY) - Main.screenPosition;
			int w = 56, h = 8;
			Rectangle box = new((int)(c.X - w / 2f), (int)c.Y, w, h);
			sb.Draw(px, new Rectangle(box.X - 1, box.Y - 1, w + 2, h + 2), Color.Black * (0.85f * a));
			sb.Draw(px, box, new Color(25, 25, 35) * (0.9f * a));
			Color fill = sp.BarColor;
			if (f < 0.2f) fill = Color.Lerp(fill, Color.White, 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 18f));
			sb.Draw(px, new Rectangle(box.X + 1, box.Y + 1, (int)((w - 2) * f), h - 2), fill * a);
			sb.Draw(px, new Rectangle(box.X + 1, box.Y + 1, (int)((w - 2) * f), 2), Color.White * (0.35f * a));
		}
		DrawEpitaphEyes(sb, px);
	}
}

public class CooldownPanelSystem : ModSystem
{
	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int i = layers.FindIndex(l => l.Name == "Vanilla: Resource Bars");
		if (i < 0) i = layers.Count; else i++;
		layers.Insert(i, new LegacyGameInterfaceLayer("TBARX: Cooldowns", () => { Draw(Main.spriteBatch); return true; }, InterfaceScaleType.UI));
	}

	static (string, string) Names(StandId id) => Loc.SkillNames(id);

	static bool calLooked;
	static System.Reflection.PropertyInfo calBasePos, calCompact;
	static System.Reflection.MethodInfo calDisplayed;

	static float CalamityRackBottom(Player p)
	{
		if (!StandLevels.Calamity) return -1;
		if (!calLooked)
		{
			calLooked = true;
			if (ModLoader.TryGetMod("CalamityMod", out Mod cal) && cal.Code != null)
			{
				const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
				var rack = cal.Code.GetType("CalamityMod.UI.CooldownRackUI");
				calBasePos = rack?.GetProperty("BaseDrawPosition", S);
				calCompact = rack?.GetProperty("CompactIcons", S);
				calDisplayed = cal.Code.GetType("CalamityMod.CalamityUtils")?.GetMethods(S)
					.FirstOrDefault(m => m.Name == "GetDisplayedCooldowns" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(Player));
			}
		}
		if (calBasePos == null || calDisplayed == null) return -1;
		try
		{
			var ps = calDisplayed.GetParameters();
			var args = new object[ps.Length];
			args[0] = p;
			for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
			if (calDisplayed.Invoke(null, args) is not System.Collections.ICollection list || list.Count == 0) return -1;
			var pos = (Vector2)calBasePos.GetValue(null);
			bool compact = calCompact != null && calCompact.GetValue(null) is bool c && c;
			return pos.Y + (compact ? 14 : 24);
		}
		catch { calBasePos = null; return -1; }
	}

	static void Draw(SpriteBatch sb)
	{
		Player p = Main.LocalPlayer;
		if (p == null || !p.active || p.dead || Main.gameMenu || Main.playerInventory || Main.ingameOptionsWindow) return;
		var sp = p.GetModPlayer<StandPlayer>();
		if (sp.Stand == StandId.None || !sp.Summoned || sp.GetStandProj() == null) return;
		bool block = sp.Stand == StandId.StarPlatinum;
		bool kc = sp.Stand == StandId.KingCrimson;
		int cd1 = block ? sp.BlockCooldown : sp.TpCooldown, max1 = block ? sp.BlockCooldownMax : sp.TpCooldownMax;
		int cd2 = sp.TsCooldown, max2 = sp.TsCooldownMax;

		var (n1, n2) = Names(sp.Stand);
		Texture2D px = TextureAssets.MagicPixel.Value;
		int buffs = 0;
		for (int i = 0; i < Player.MaxBuffs; i++) if (p.buffType[i] > 0 && p.buffTime[i] > 0) buffs++;
		int buffRows = (buffs + 10) / 11;
		int rows = kc ? 3 : 2;
		float nameW = Math.Max(Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(n1).X, Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(n2).X) * 0.62f;
		int w = Math.Max(150, (int)nameW + 21 + 12 + 34), rowH = 22, pad = 6;
		int x = 20, y = 76 + buffRows * 50 + 6;
		float calBottom = CalamityRackBottom(p);
		if (calBottom > 0) y = Math.Max(y, (int)calBottom + 6);
		Color tint = sp.AuraColor;
		Rectangle panel = new(x, y, w, rowH * rows + pad + 16);
		sb.Draw(px, new Rectangle(panel.X - 2, panel.Y - 2, panel.Width + 4, panel.Height + 4), new Color(10, 10, 20) * 0.75f);
		sb.Draw(px, panel, new Color(40, 50, 100) * 0.55f);
		sb.Draw(px, new Rectangle(panel.X, panel.Y, panel.Width, 2), tint * 0.8f);
		Utils.DrawBorderString(sb, StandPlayer.StandName(sp.Stand), new Vector2(x + pad, y + 3), Color.Lerp(tint, Color.White, 0.5f), 0.7f);
		Row(sb, px, x + pad, y + 18, w - pad * 2, "1", n1, cd1, max1, sp.DenyFlash1, tint);
		Row(sb, px, x + pad, y + 18 + rowH, w - pad * 2, "2", n2, cd2, max2, sp.DenyFlash2, tint);
		if (kc) Row(sb, px, x + pad, y + 18 + rowH * 2, w - pad * 2, Loc.T("UI.PassiveKey"), Loc.T("Skills.KingCrimson.Passive"), sp.EpitaphCd, sp.EpitaphCdMax, 0, tint);
	}

	static void Row(SpriteBatch sb, Texture2D px, int x, int y, int w, string key, string name, int cd, int max, int flash, Color tint, string right = null)
	{
		bool flashOn = flash > 0 && flash / 4 % 2 == 0;
		Rectangle k = new(x, y, 16, 16);
		sb.Draw(px, new Rectangle(k.X - 1, k.Y - 1, k.Width + 2, k.Height + 2), flashOn ? new Color(255, 70, 70) : Color.Black * 0.8f);
		sb.Draw(px, k, new Color(25, 25, 40));
		Utils.DrawBorderString(sb, key, new Vector2(k.X + 8, k.Y + 9), new Color(255, 220, 120), 0.75f, 0.5f, 0.5f);
		Utils.DrawBorderString(sb, name, new Vector2(x + 21, y - 2), cd > 0 ? new Color(190, 190, 200) : Color.White, 0.62f);
		int bx = x + 21, by = y + 10, bw = w - 21, bh = 6;
		float ready = max > 0 && cd > 0 ? 1f - MathHelper.Clamp(cd / (float)max, 0f, 1f) : 1f;
		sb.Draw(px, new Rectangle(bx - 1, by - 1, bw + 2, bh + 2), (flashOn ? new Color(255, 70, 70) : Color.Black) * 0.85f);
		sb.Draw(px, new Rectangle(bx, by, bw, bh), new Color(20, 20, 30) * 0.9f);
		Color fill = cd > 0 ? Color.Lerp(tint, Color.Gray, 0.35f) : tint;
		sb.Draw(px, new Rectangle(bx, by, (int)(bw * ready), bh), fill);
		sb.Draw(px, new Rectangle(bx, by, (int)(bw * ready), 2), Color.White * 0.3f);
		if (right != null) Utils.DrawBorderString(sb, right, new Vector2(x + w, y - 2), new Color(170, 255, 170), 0.62f, 1f, 0f);
		else if (cd > 0)
		{
			int secs = (cd + 59) / 60;
			string t = secs >= 60 ? $"{secs / 60}:{secs % 60:00}" : secs + "s";
			Utils.DrawBorderString(sb, t, new Vector2(x + w, y - 2), Color.White, 0.62f, 1f, 0f);
		}
	}
}
