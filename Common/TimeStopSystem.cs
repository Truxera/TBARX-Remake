using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using ReLogic.Content;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;
using Terraria.UI;
using TBARX.Content;

namespace TBARX.Common;

public class GrayShaderData : ScreenShaderData
{
	public static Vector2 CenterA, CenterB;
	public const int MaxExtra = 15;
	public static readonly Vector2[] Extra = new Vector2[MaxExtra * 2];
	static readonly Vector4[] movers = new Vector4[MaxExtra];
	public static float Aspect = 1.78f, Strength, Amount, Radius = 0.08f, RingR;

	public GrayShaderData(Asset<Effect> effect, string pass) : base(effect, pass) { }

	public override void Apply()
	{
		Effect fx = Shader;
		fx.Parameters["imageSize"]?.SetValue(new Vector2(Aspect, Strength));
		fx.Parameters["pixelation"]?.SetValue(RingR);
		fx.Parameters["frame"]?.SetValue(new Vector4(CenterA.X, CenterA.Y, CenterB.X, CenterB.Y));
		fx.Parameters["offset"]?.SetValue(new Vector2(Amount, Radius));
		for (int k = 0; k < MaxExtra; k++) movers[k] = new Vector4(Extra[k * 2].X, Extra[k * 2].Y, Extra[k * 2 + 1].X, Extra[k * 2 + 1].Y);
		fx.Parameters["movers"]?.SetValue(movers);
		fx.CurrentTechnique.Passes[0].Apply();
	}
}

public class TimeStopSystem : ModSystem
{
	public static bool Frozen;
	public static int OwnerId = -1;
	public sealed class Stopper { public int Player; public Color Tint; public int Age; }
	public static readonly List<Stopper> Stoppers = new();
	public static bool IsStopper(int player) { foreach (var st in Stoppers) if (st.Player == player) return true; return false; }
	public static bool StartFxDone => Frozen && FxTimer >= FxLen;
	public static int FxTimer;
	public static int FxLen = 64, EndLen = 34;
	public static int EndFx = -1;
	public static Color Tint = Color.White;
	public static Vector2 Origin;
	public static Vector2 StandPos;
	static int lastOwner = -1;

	static readonly Dictionary<int, (int dmg, float kb, int dir, DamageClass cls, int biggest)> pending = new();

	public static void AddPending(NPC n, int dmg, float kb, int dir, DamageClass cls = null)
	{
		pending.TryGetValue(n.whoAmI, out var v);
		bool bigger = dmg >= v.biggest || v.cls == null;
		pending[n.whoAmI] = (v.dmg + dmg, Math.Max(v.kb, kb), dir, bigger ? (cls ?? DamageClass.Default) : v.cls, Math.Max(v.biggest, dmg));
	}

	static void ApplyPending()
	{
		applying = true;
		try
		{
			foreach (var kv in pending)
			{
				NPC n = Main.npc[kv.Key];
				if (!n.active) continue;
				var hit = new NPC.HitInfo { Damage = kv.Value.dmg, SourceDamage = kv.Value.dmg, DamageType = kv.Value.cls ?? DamageClass.Default, HitDirection = kv.Value.dir, Knockback = kv.Value.kb, Crit = false };
				n.StrikeNPC(hit, false, false);
				if (Net.Server) NetMessage.SendStrikeNPC(n, hit);
			}
		}
		finally { applying = false; pending.Clear(); }
	}

	static List<(int npc, int dmg)> PendingBursts()
	{
		var l = new List<(int, int)>();
		foreach (var kv in pending) if (Main.npc[kv.Key].active) l.Add((kv.Key, kv.Value.dmg));
		return l;
	}

	static void ImpactBurst(NPC n, int dmg)
	{
		if (Main.dedServ) return;
		int count = Math.Clamp(6 + dmg / 25, 6, 40);
		for (int k = 0; k < count; k++)
		{
			Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(3f, 9f);
			Dust d = Dust.NewDustPerfect(n.Center + Main.rand.NextVector2Circular(n.width * 0.4f, n.height * 0.4f), DustID.FireworksRGB, v, 0, Color.Lerp(Tint, Color.White, Main.rand.NextFloat(0.5f)), Main.rand.NextFloat(0.9f, 1.5f));
			d.noGravity = true;
		}
	}

	static double savedTime;
	static bool savedDay;

	static void MarkProjectiles(bool existed)
	{
		for (int i = 0; i < Main.maxProjectiles; i++)
			if (Main.projectile[i].active)
			{
				var g = Main.projectile[i].GetGlobalProjectile<TimeStopProjectile>();
				g.ExistedBeforeStop = existed;
				g.EmitWhileFrozen = existed && g.DustType >= 0 && Main.GameUpdateCount - g.DustTick <= 10;
			}
	}

	public static void RequestBegin(int player, Color tint, int castTicks)
	{
		if (Net.Client)
		{
			var p = Net.Packet(Msg.TsBegin); p.Write((byte)player); Net.WriteColor(p, tint); p.Write(castTicks); p.Send();
		}
		else AuthorityBegin(player, tint, castTicks);
	}

	public static void RequestEnd(int player)
	{
		if (Net.Client) { var p = Net.Packet(Msg.TsEndMine); p.Write((byte)player); p.Send(); }
		else AuthorityEnd(player);
	}

	public static void AuthorityBegin(int player, Color tint, int castTicks)
	{
		if (IsStopper(player)) return;
		if (Frozen && castTicks > 0) return;
		bool initial = !Frozen;
		AddStopperLocal(player, tint, castTicks, initial);
		if (Net.Server) { var p = Net.Packet(Msg.TsAdd); p.Write((byte)player); Net.WriteColor(p, tint); p.Write(castTicks); p.Write(initial); p.Send(); }
	}

	public static void AuthorityEnd(int player)
	{
		if (!IsStopper(player)) return;
		Color tint = Tint;
		foreach (var st in Stoppers) if (st.Player == player) tint = st.Tint;
		RemoveStopperLocal(player);
		if (Stoppers.Count > 0)
		{
			if (Net.Server) { var p = Net.Packet(Msg.TsRemove); p.Write((byte)player); p.Send(); }
			return;
		}
		var bursts = PendingBursts();
		if (Net.Server)
		{
			var p = Net.Packet(Msg.TsGlobalEnd); p.Write((byte)player); Net.WriteColor(p, tint);
			p.Write((short)bursts.Count); foreach (var (npc, dmg) in bursts) { p.Write((short)npc); p.Write(dmg); }
			p.Send();
		}
		GlobalEndLocal(player, tint, bursts);
	}

	public static void AddStopperLocal(int player, Color tint, int castTicks, bool initial)
	{
		if (IsStopper(player)) return;
		if (initial || !Frozen)
		{
			MarkProjectiles(true);
			SnapshotNPCs();
			FxLen = Math.Max(30, castTicks);
			pending.Clear();
			Stoppers.Clear();
			Frozen = true; OwnerId = player; Tint = tint; FxTimer = 0; EndFx = -1;
			Origin = Main.player[player].Center;
			savedTime = Main.time; savedDay = Main.dayTime;
			Shake(Origin, 8f);
		}
		Stoppers.Add(new Stopper { Player = player, Tint = tint });
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player pl = Main.player[i];
			if (i == player || !pl.active || pl.dead || IsStopper(i)) continue;
			pl.GetModPlayer<StandPlayer>().GetStandMinion()?.TimeStoppedByOther();
		}
		if (!initial && player != Main.myPlayer && !Main.dedServ)
		{
			var sp = Main.player[player].GetModPlayer<StandPlayer>();
			var st = sp.GetStandMinion();
			st?.RemoteJoined(st.JoinTicks(sp));
		}
	}

	public static void RemoveStopperLocal(int player)
	{
		Stoppers.RemoveAll(st => st.Player == player);
		lastOwner = player;
		if (player != Main.myPlayer && !Main.dedServ) Main.player[player].GetModPlayer<StandPlayer>().GetStandMinion()?.RemoteLeft();
	}

	public static void GlobalEndLocal(int last, Color tint, List<(int npc, int dmg)> bursts)
	{
		MarkProjectiles(false);
		npcSnap.Clear();
		Stoppers.Clear();
		bool was = Frozen;
		lastOwner = last;
		Frozen = false; OwnerId = -1; Tint = tint; EndFx = 0;
		Origin = last >= 0 && last < Main.maxPlayers ? Main.player[last].Center : Origin;
		if (Net.Authority) ApplyPending();
		if (bursts != null) foreach (var (npc, dmg) in bursts) if (npc >= 0 && npc < Main.maxNPCs && Main.npc[npc].active) ImpactBurst(Main.npc[npc], dmg);
		if (was) Shake(Origin, 5f);
		if (was && last >= 0 && last < Main.maxPlayers) Main.player[last].GetModPlayer<StandPlayer>().GetStandMinion()?.PlayRestoreSound();
		foreach (Player pl in Main.player) if (pl.active) pl.GetModPlayer<StandPlayer>().OnTimeResumed();
	}

	public static void SendState(int toClient)
	{
		if (!Net.Server || !Frozen) return;
		var p = Net.Packet(Msg.TsState);
		p.Write((byte)OwnerId); p.Write(FxTimer); p.Write(FxLen);
		p.Write((byte)Stoppers.Count);
		foreach (var st in Stoppers) { p.Write((byte)st.Player); Net.WriteColor(p, st.Tint); }
		p.Send(toClient);
	}

	public static void ReadState(System.IO.BinaryReader r)
	{
		int owner = r.ReadByte(); int fx = r.ReadInt32(); int len = r.ReadInt32();
		int n = r.ReadByte();
		Stoppers.Clear();
		for (int i = 0; i < n; i++) Stoppers.Add(new Stopper { Player = r.ReadByte(), Tint = Net.ReadColor(r) });
		if (n == 0) return;
		MarkProjectiles(true); SnapshotNPCs();
		Frozen = true; OwnerId = owner; FxTimer = fx; FxLen = len; EndFx = -1; Tint = Stoppers[0].Tint;
		savedTime = Main.time; savedDay = Main.dayTime;
	}

	public static Vector2 StandCenter(int player)
	{
		for (int i = 0; i < Main.maxProjectiles; i++)
		{
			Projectile pr = Main.projectile[i];
			if (pr.active && pr.owner == player && pr.ModProjectile is StandMinion) return pr.Center;
		}
		return Main.player[player].Center;
	}

	static void Shake(Vector2 origin, float strength)
	{
		if (Main.dedServ) return;
		Main.instance.CameraModifiers.Add(new PunchCameraModifier(origin, Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2(), strength, 10f, 24, 2000f, "TBARX_TimeStop"));
	}

	const string FilterKey = "TBARX:TimeStopGray";
	static bool shaderReady;

	public override void PostSetupContent()
	{
		if (Main.dedServ) return;
		try
		{
			if (!Mod.HasAsset("Assets/Effects/TimeStopGray")) return;
			var fx = Mod.Assets.Request<Effect>("Assets/Effects/TimeStopGray", AssetRequestMode.ImmediateLoad);
			Filters.Scene[FilterKey] = new Filter(new GrayShaderData(fx, "p0"), EffectPriority.VeryHigh);
			Filters.Scene[FilterKey].Load();
			shaderReady = true;
		}
		catch (Exception e) { shaderReady = false; Mod.Logger.Warn("Grayscale shader unavailable, using the simple effect: " + e.Message); }
	}

	static void UpdateGray()
	{
		if (!shaderReady) return;
		try
		{
			bool on = Frozen || (EndFx >= 0 && EndFx <= EndLen);
			if (!on) { if (Filters.Scene[FilterKey].IsActive()) Filters.Scene.Deactivate(FilterKey); return; }
			if (!Filters.Scene[FilterKey].IsActive()) Filters.Scene.Activate(FilterKey);
			Player me = OwnerId >= 0 ? Main.player[OwnerId] : (lastOwner >= 0 ? Main.player[lastOwner] : Main.LocalPlayer);
			for (int k = 0; k < GrayShaderData.Extra.Length; k++) GrayShaderData.Extra[k] = new Vector2(-50f, -50f);
			float H = Main.screenHeight, zoom = Main.GameViewMatrix.Zoom.X;
			float far = Math.Max(Main.screenWidth, H) * 0.85f;
			Vector2 z(Vector2 w) => Vector2.Transform(w - Main.screenPosition, Main.GameViewMatrix.ZoomMatrix) / H;
			GrayShaderData.Aspect = Main.screenWidth / H;
			GrayShaderData.Radius = 75f * zoom / H;
			float R, gray, s;
			if (Frozen)
			{
				int OUT = (int)(FxLen * 0.38f), BACK = FxLen - OUT;
				int tt = FxTimer;
					Vector2 stand = StandCenter(me.whoAmI);
					GrayShaderData.CenterA = z(stand); GrayShaderData.CenterB = z(me.Center);
					Vector2 screenMid = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
					var others = new List<int>();
					foreach (var st in Stoppers) if (st.Player != me.whoAmI) others.Add(st.Player);
					others.Sort((a, b) => Vector2.DistanceSquared(Main.player[a].Center, screenMid).CompareTo(Vector2.DistanceSquared(Main.player[b].Center, screenMid)));
					int e = 0;
					foreach (int pl in others)
					{
						if (e + 1 >= GrayShaderData.Extra.Length) break;
						GrayShaderData.Extra[e++] = z(Main.player[pl].Center);
						GrayShaderData.Extra[e++] = z(StandCenter(pl));
					}
					if (!IsStopper(me.whoAmI) && StartFxDone) GrayShaderData.CenterA = GrayShaderData.CenterB = new Vector2(-50f, -50f);
				if (tt <= OUT) { float u = tt / (float)OUT; R = far * (1f - (1f - u) * (1f - u)); gray = 0f; s = 1f; }
				else if (tt <= OUT + BACK) { float v = (tt - OUT) / (float)BACK; R = far * (1f - v * v); gray = 1f; s = 1f; }
				else { R = 0f; gray = 1f; s = 0f; }
			}
			else
			{
				float u = EndFx / (float)EndLen;
				R = far * (1f - u * u); gray = 0f; s = 0f;
				GrayShaderData.CenterA = GrayShaderData.CenterB = z(me.Center);
			}
			GrayShaderData.Amount = gray; GrayShaderData.Strength = s; GrayShaderData.RingR = R / H;
		}
		catch (Exception e) { shaderReady = false; Filters.Scene.Deactivate(FilterKey); Main.NewText(Loc.T("Messages.ShaderDisabled", e.Message), 255, 120, 120); }
	}

	public override void Load()
	{
		On_NPC.UpdateNPC += NPCUpdate;
		On_NPC.StrikeNPC_HitInfo_bool_bool += NPCStrike;
		On_Projectile.Update += ProjectileUpdate;
		On_NPC.AI += NPCAI;
		On_Dust.NewDust += DustHook;
		HookForeignSystems();
	}

	static readonly (string mod, string type, string method)[] foreignSystems =
	{
		("WoTM", "WoTM.Content.NPCs.ExoMechs.ArtemisAndApollo.ExoTwinsStateManager", "PostUpdateNPCs"),
		("WoTM", "WoTM.Content.NPCs.ExoMechs.ComboAttacks.ExoMechComboAttackManager", "PostUpdateNPCs"),
		("WoTM", "WoTM.Content.NPCs.ExoMechs.FightManagers.ExoMechFightStateManager", "PostUpdateNPCs"),
	};

	delegate void OrigSystemMethod(object self);
	static void SkipWhileFrozen(OrigSystemMethod orig, object self) { if (!Frozen) orig(self); }

	void HookForeignSystems()
	{
		foreach (var (modName, typeName, methodName) in foreignSystems)
		{
			try
			{
				if (!ModLoader.TryGetMod(modName, out Mod other)) continue;
				var m = other.Code?.GetType(typeName)?.GetMethod(methodName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
				if (m == null) { Mod.Logger.Warn($"Time stop: {typeName}.{methodName} not found (different {modName} version?)"); continue; }
				MonoModHooks.Add(m, (Action<OrigSystemMethod, object>)SkipWhileFrozen);
			}
			catch (Exception e) { Mod.Logger.Warn($"Time stop: could not pause {typeName}: {e.Message}"); }
		}
	}

	public override void Unload()
	{
		On_NPC.UpdateNPC -= NPCUpdate;
		On_NPC.StrikeNPC_HitInfo_bool_bool -= NPCStrike;
		On_Projectile.Update -= ProjectileUpdate;
		On_NPC.AI -= NPCAI;
		On_Dust.NewDust -= DustHook;
		Frozen = false; Stoppers.Clear();
	}

	static bool applying;

	static int NPCStrike(On_NPC.orig_StrikeNPC_HitInfo_bool_bool orig, NPC self, NPC.HitInfo hit, bool fromNet, bool noPlayerInteraction)
	{
		if (Frozen && !applying)
		{
			if (Net.Authority) AddPending(self, hit.Damage, hit.Knockback, hit.HitDirection, hit.DamageType);
			return 0;
		}
		return orig(self, hit, fromNet, noPlayerInteraction);
	}

	static void NPCUpdate(On_NPC.orig_UpdateNPC orig, NPC self, int i)
	{
		if (Frozen) return;
		orig(self, i);
	}

	static bool OwnerKeepsRunning(Projectile p)
	{
		if (p.ModProjectile is StandMinion || p.ModProjectile is KnifeProjectile) return true;
		if (p.minion || p.sentry || Main.projPet[p.type] || Main.projHook[p.type] || p.bobber) return true;
		Player o = Main.player[p.owner];
		if (o.heldProj == p.whoAmI) return true;
		if (p.ownerHitCheck || ProjectileID.Sets.IsAWhip[p.type]) return true;
		return false;
	}

	static bool ShouldFreeze(Projectile p)
	{
		if (p.owner < 0 || p.owner >= Main.maxPlayers || !IsStopper(p.owner)) return true;
		var g = p.GetGlobalProjectile<TimeStopProjectile>();
		if (!g.ExistedBeforeStop) return false;
		return !OwnerKeepsRunning(p);
	}

	static Projectile updating;

	static void ProjectileUpdate(On_Projectile.orig_Update orig, Projectile self, int i)
	{
		if (Frozen && self.active && ShouldFreeze(self))
		{
			if (!Main.dedServ) FrozenParticles(self);
			return;
		}
		var prev = updating; updating = self;
		try { orig(self, i); }
		finally { updating = prev; }
	}

	static int DustHook(On_Dust.orig_NewDust orig, Vector2 pos, int w, int h, int type, float sx, float sy, int alpha, Color color, float scale)
	{
		int idx = orig(pos, w, h, type, sx, sy, alpha, color, scale);
		if (updating != null && idx >= 0 && idx < Main.maxDust)
		{
			Dust d = Main.dust[idx];
			var g = updating.GetGlobalProjectile<TimeStopProjectile>();
			g.DustType = d.type; g.DustColor = d.color; g.DustAlpha = d.alpha; g.DustScale = d.scale;
			g.DustNoLight = d.noLight; g.DustTick = Main.GameUpdateCount;
		}
		return idx;
	}

	static void FrozenParticles(Projectile p)
	{
		var g = p.GetGlobalProjectile<TimeStopProjectile>();
		if (g.DustType < 0 || g.LastFrozenFx == Main.GameUpdateCount) return;
		g.LastFrozenFx = Main.GameUpdateCount;
		if (!g.EmitWhileFrozen) return;
		if (Main.GameUpdateCount % 2 != 0) return;
		Vector2 at = p.Center + Main.rand.NextVector2Circular(p.width * 0.25f + 1f, p.height * 0.25f + 1f);
		Dust d = Dust.NewDustPerfect(at, g.DustType, Vector2.Zero, g.DustAlpha, g.DustColor, Math.Max(0.6f, g.DustScale * 0.9f));
		d.noGravity = true; d.noLight = g.DustNoLight; d.velocity = Vector2.Zero; d.fadeIn = 0f;
	}

	static readonly Dictionary<int, (int type, Vector2 pos, Vector2 vel)> npcSnap = new();

	static void SnapshotNPCs()
	{
		npcSnap.Clear();
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (n.active) npcSnap[i] = (n.type, n.position, n.velocity);
		}
	}

	static void HoldNPCs()
	{
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active) { npcSnap.Remove(i); continue; }
			if (npcSnap.TryGetValue(i, out var s) && s.type == n.type) { n.position = s.pos; n.velocity = s.vel; }
			else npcSnap[i] = (n.type, n.position, n.velocity);
		}
	}

	static void NPCAI(On_NPC.orig_AI orig, NPC self)
	{
		if (Frozen) return;
		orig(self);
	}

	public override void PreUpdateNPCs()
	{
		if (!Frozen) return;
		HoldNPCs();
		foreach (var st in Stoppers)
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (n.active && n.immune[st.Player] > 0) n.immune[st.Player]--;
			}
	}
	public override void PostUpdateNPCs() { if (Frozen) HoldNPCs(); }

	public override void PostUpdateTime()
	{
		if (Frozen) { Main.time = savedTime; Main.dayTime = savedDay; }
	}

	public override void PostUpdateEverything()
	{
		if (Frozen) { FxTimer++; HoldNPCs(); foreach (var st in Stoppers) st.Age++; }
		if (Frozen && Net.Authority)
			for (int i = Stoppers.Count - 1; i >= 0; i--)
			{
				var st = Stoppers[i];
				Player pl = Main.player[st.Player];
				if (!pl.active || pl.dead || st.Age > 60 * 30) AuthorityEnd(st.Player);
			}
		if (EndFx >= 0 && ++EndFx > EndLen + 36) EndFx = -1;
		if (!Main.dedServ) UpdateGray();
	}

	public override void OnWorldUnload() { Frozen = false; OwnerId = -1; EndFx = -1; Stoppers.Clear(); pending.Clear(); if (shaderReady && !Main.dedServ) Filters.Scene.Deactivate(FilterKey); }

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		layers.Insert(0, new LegacyGameInterfaceLayer("TBARX: TimeStop FX", () =>
		{
			try { DrawFx(Main.spriteBatch); } catch (Exception e) { Mod.Logger.Warn("Time stop FX: " + e.Message); }
			return true;
		}, InterfaceScaleType.None));
	}

	static Texture2D ring, vignette;
	static BlendState invert;

	static Texture2D Make(int n, Func<float, float> alpha, bool white)
	{
		var tex = new Texture2D(Main.graphics.GraphicsDevice, n, n);
		var data = new Color[n * n];
		float c = (n - 1) / 2f;
		for (int y = 0; y < n; y++)
			for (int x = 0; x < n; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
				float a = MathHelper.Clamp(alpha(d), 0f, 1f);
				data[y * n + x] = white ? new Color(a, a, a, a) : new Color(0f, 0f, 0f, a);
			}
		tex.SetData(data);
		return tex;
	}

	static void DrawRingPulse(SpriteBatch sb, int age, float alpha, Color tint)
	{
		int OUT = (int)(FxLen * 0.38f), BACK = FxLen - OUT;
		if (age < 0 || age > OUT + BACK) return;
		float far = Math.Max(Main.screenWidth, Main.screenHeight) * 0.85f, r, a;
		if (age <= OUT) { float u = age / (float)OUT; r = far * (1f - (1f - u) * (1f - u)); a = 0.9f; }
		else { float v = (age - OUT) / (float)BACK; r = far * (1f - v * v); a = 0.9f * (1f - 0.7f * v); }
		DrawRing(sb, r, tint * (a * alpha));
	}

	static void DrawRingReturn(SpriteBatch sb, int age, Color tint)
	{
		int T = EndLen;
		if (age < 0 || age > T) return;
		float u = age / (float)T, far = Math.Max(Main.screenWidth, Main.screenHeight) * 0.85f;
		Vector2 c = lastOwner >= 0 && lastOwner < Main.maxPlayers ? Main.player[lastOwner].Center : Origin;
		DrawRing(sb, far * (1f - u * u), tint * (0.3f + 0.6f * u), c);
	}

	static void DrawRing(SpriteBatch sb, float radius, Color color, Vector2? center = null)
	{
		if (radius < 4f) return;
		Vector2 pos = (center ?? (Frozen && OwnerId >= 0 ? StandCenter(OwnerId) : Origin)) - Main.screenPosition;
		sb.Draw(ring, pos, null, color, 0f, new Vector2(ring.Width / 2f), radius * 2f / ring.Width, SpriteEffects.None, 0f);
	}

	static void DrawFx(SpriteBatch sb)
	{
		if (!Frozen && EndFx < 0) return;
		ring ??= Make(512, d => { float a = 1f - Math.Abs(d - 0.95f) / 0.035f; return a * a * (a > 0 ? 1 : 0); }, true);
		vignette ??= Make(128, d => { float a = (d - 0.40f) / 0.60f; return a * a; }, false);
		Texture2D px = TextureAssets.MagicPixel.Value;
		Rectangle full = new(0, 0, Main.screenWidth, Main.screenHeight);
		int t = Frozen ? FxTimer : -1;
		int e = EndFx;

		bool inv = Frozen ? (t < 4 || (t >= 7 && t < 10) || (t >= 13 && t < 15)) : (e >= 0 && (e < 3 || (e >= 6 && e < 8)));
		if (inv && !shaderReady)
		{
			invert ??= new BlendState
			{
				ColorSourceBlend = Blend.InverseDestinationColor, ColorDestinationBlend = Blend.Zero,
				AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One
			};
			sb.End();
			sb.Begin(SpriteSortMode.Deferred, invert, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
			sb.Draw(px, full, Color.White);
			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
		}

		if (Frozen)
		{
			float fade = Math.Min(1f, t / 25f);
			if (!shaderReady) sb.Draw(px, full, new Color(110, 125, 170) * (0.20f * fade));
			sb.Draw(vignette, full, Color.White * (0.55f * fade));
			DrawRingPulse(sb, t, 1f, Tint);
			DrawRingPulse(sb, t - (int)(FxLen * 0.07f), 0.7f, Color.White);
			int fl = (int)(FxLen * 0.2f);
			if (t < fl) sb.Draw(px, full, Color.White * (0.85f * (1f - t / (float)fl)));
		}
		else
		{
			DrawRingReturn(sb, e, Color.White);
			if (e < 14) sb.Draw(px, full, Color.White * (0.55f * (1f - e / 14f)));
		}
	}
}

public class TimeStopProjectile : GlobalProjectile
{
	public override bool InstancePerEntity => true;
	public bool ExistedBeforeStop;
	public int DustType = -1, DustAlpha;
	public Color DustColor;
	public float DustScale = 1f;
	public bool DustNoLight;
	public uint DustTick, LastFrozenFx;
	public bool EmitWhileFrozen;

	public override void OnSpawn(Projectile projectile, IEntitySource source) => ExistedBeforeStop = false;
}
