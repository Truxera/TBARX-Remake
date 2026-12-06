using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public static class MagiFx
{
	public static readonly Color Fire = new(255, 120, 30);
	public static readonly Color Hot = new(255, 225, 120);
	public static Color Heat(float t) => Color.Lerp(Hot, new Color(255, 60, 15), MathHelper.Clamp(t, 0f, 1f));

	static Texture2D soft, ring;
	public static Texture2D Soft => soft ??= Make(64, (d) => { float v = Math.Max(0f, 1f - d); return v * v; });
	public static Texture2D Ring => ring ??= Make(128, (d) => { float v = Math.Max(0f, 1f - Math.Abs(d - 0.86f) / 0.14f); return v * v; });

	static Texture2D Make(int n, Func<float, float> f)
	{
		var t = new Texture2D(Main.graphics.GraphicsDevice, n, n);
		var c = new Color[n * n];
		for (int y = 0; y < n; y++)
			for (int x = 0; x < n; x++)
			{
				float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
				float a = f((float)Math.Sqrt(dx * dx + dy * dy));
				c[y * n + x] = new Color(a, a, a, a);
			}
		t.SetData(c);
		return t;
	}

	public static void Unload() { soft = null; ring = null; }

	public static Dust D(Vector2 at, int type, Vector2 v, Color c = default, float scale = 1f, int alpha = 0)
	{
		Dust d = Dust.NewDustPerfect(at, type, v, alpha, c, scale); TimeStopWorldFx.Mark(d);
		d.noGravity = true;
		return d;
	}

	public static void Explosion(Vector2 at, float radius, float power = 1f)
	{
		if (Main.dedServ) return;
		MagiBooms.Add(at, radius, power);
		int n = (int)(10 + radius * 0.22f * power);
		for (int i = 0; i < n; i++)
		{
			Vector2 v = Main.rand.NextVector2Circular(1f, 1f) * radius * Main.rand.NextFloat(0.06f, 0.12f);
			D(at + Main.rand.NextVector2Circular(radius * 0.3f, radius * 0.3f), DustID.Torch, v, default, Main.rand.NextFloat(1.6f, 2.8f)).fadeIn = 0.6f;
		}
		for (int i = 0; i < n / 2; i++)
		{
			Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * radius * Main.rand.NextFloat(0.08f, 0.16f);
			D(at, DustID.FireworksRGB, v, Heat(Main.rand.NextFloat()), Main.rand.NextFloat(0.8f, 1.3f));
		}
		for (int i = 0; i < n / 3; i++)
		{
			Dust d = Dust.NewDustPerfect(at + Main.rand.NextVector2Circular(radius * 0.5f, radius * 0.5f), DustID.Smoke, new Vector2(0f, -Main.rand.NextFloat(0.5f, 1.5f)), 120, new Color(60, 40, 30), Main.rand.NextFloat(1.2f, 2f));
			TimeStopWorldFx.Mark(d);
		}
		Lighting.AddLight(at, new Vector3(1.4f, 0.7f, 0.2f) * power);
	}

	public static int Blast(Player o, Vector2 at, float rx, float ry, int dmg, float kb, int pen = 0, float shapePow = 2f, Func<NPC, bool> skip = null)
	{
		if (o.whoAmI != Main.myPlayer || dmg <= 0) return 0;
		int hits = 0;
		int burn = MagiBurn.DamageFor(o);
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active || n.friendly || n.dontTakeDamage || (n.lifeMax <= 5 && n.type != NPCID.TargetDummy)) continue;
			if (skip != null && skip(n)) continue;
			Rectangle hb = n.Hitbox;
			float dx = Math.Max(0f, Math.Max(hb.Left - at.X, at.X - hb.Right)) / rx;
			float dy = Math.Max(0f, Math.Max(hb.Top - at.Y, at.Y - hb.Bottom)) / ry;
			if (Math.Pow(dx, shapePow) + Math.Pow(dy, shapePow) > 1.0) continue;
			int dir = n.Center.X >= o.Center.X ? 1 : -1;
			bool crit = Main.rand.Next(100) < o.GetTotalCritChance(DamageClass.Magic);
			var mods = n.GetIncomingStrikeModifiers(DamageClass.Magic, dir);
			mods.ArmorPenetration += pen;
			DamageColor.Strike(o, n, mods.ToHitInfo(dmg, crit, kb, true, o.luck));
			MagiBurn.Apply(n, burn, o.whoAmI);
			hits++;
		}
		return hits;
	}

	public static bool Enemy(NPC n) => n.active && !n.friendly && !n.dontTakeDamage && (n.lifeMax > 5 || n.type == NPCID.TargetDummy);

	public static NPC Nearest(Vector2 from, float range, Projectile src)
	{
		NPC best = null; float bd = range;
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC n = Main.npc[i];
			if (!n.active || !n.CanBeChasedBy(src)) continue;
			float d = Vector2.Distance(from, n.Center);
			if (d < bd) { bd = d; best = n; }
		}
		return best;
	}

	static uint lastBoomSound;
	public static void BoomSound(Vector2 at, float vol, int minGap)
	{
		if (Main.dedServ || Main.GameUpdateCount - lastBoomSound < minGap) return;
		lastBoomSound = Main.GameUpdateCount;
		SoundEngine.PlaySound(SoundID.Item74 with { Volume = vol, Pitch = Main.rand.NextFloat(-0.2f, 0.15f), MaxInstances = 6 }, at);
	}
}

public class MagiBooms : ModSystem
{
	sealed class Boom { public Vector2 Pos; public float Radius, Power; public int T, Max; public bool Front; }
	static readonly List<Boom> list = new();

	public static void Add(Vector2 at, float radius, float power, bool front = false)
	{
		if (Main.dedServ || list.Count > 120) return;
		list.Add(new Boom { Pos = at, Radius = radius, Power = power, Max = (int)(16 + radius * 0.06f), Front = front });
	}

	static double lastFrontFrame = -1;
	public static void DrawFront()
	{
		if (lastFrontFrame == Main.timeForVisualEffects) return;
		lastFrontFrame = Main.timeForVisualEffects;
		foreach (var b in list) if (b.Front) DrawOne(b, true);
	}

	static void DrawOne(Boom b, bool alphaBlend)
	{
		Texture2D soft = MagiFx.Soft, ring = MagiFx.Ring;
		float p = b.T / (float)b.Max;
		Vector2 at = b.Pos - Main.screenPosition;
		float fa = (1f - p) * (1f - p) * Math.Min(1f, b.Power);
		float r = b.Radius * (0.7f + 0.6f * (float)Math.Sqrt(p));
		float rr = b.Radius * (0.3f + 1.05f * (float)Math.Sqrt(p));
		Color c1 = MagiFx.Heat(p * 1.3f) * (0.75f * fa), c2 = Color.White * (0.55f * fa * (1f - p)), c3 = MagiFx.Heat(0.3f + p) * (0.8f * (1f - p));
		if (alphaBlend) { c1.A = 0; c2.A = 0; c3.A = 0; }
		Main.EntitySpriteDraw(soft, at, null, c1, 0f, soft.Size() / 2f, r * 2.2f / soft.Width, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(soft, at, null, c2, 0f, soft.Size() / 2f, r * 0.9f / soft.Width, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(ring, at, null, c3, 0f, ring.Size() / 2f, rr * 2f / ring.Width, SpriteEffects.None, 0);
	}

	public override void PostUpdateEverything()
	{
		for (int i = list.Count - 1; i >= 0; i--) if (++list[i].T >= list[i].Max) list.RemoveAt(i);
	}

	public override void OnWorldUnload() => list.Clear();
	public override void Unload() { list.Clear(); MagiFx.Unload(); }

	public override void PostDrawTiles()
	{
		if (!list.Exists(b => !b.Front)) return;
		var sb = Main.spriteBatch;
		sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (var b in list) if (!b.Front) DrawOne(b, false);
		sb.End();
	}
}

public class MagiBurn : GlobalNPC
{
	public override bool InstancePerEntity => true;
	public int Ticks, Damage, Owner = -1, Sec;
	public static bool Striking;

	public static int DamageFor(Player p)
	{
		var sp = p.GetModPlayer<StandPlayer>();
		float fb = StandMinion.FireballBase(MagiciansRedStand.Data, sp.Level);
		return Math.Max(1, (int)Math.Round(StandDamage.Total(p, DamageClass.Magic).ApplyTo(fb * StandLevels.MagiBurnPct)));
	}

	public static void Apply(NPC n, int dmg, int owner, bool send = true)
	{
		if (n == null || !n.active || dmg <= 0 || Striking) return;
		var g = n.GetGlobalNPC<MagiBurn>();
		if (g.Ticks <= 0) g.Sec = 0;
		if (g.Ticks <= 0 || dmg > g.Damage || g.Owner < 0 || !Main.player[g.Owner].active) { g.Damage = dmg; g.Owner = owner; }
		g.Ticks = StandLevels.MagiBurnTicks;
		n.AddBuff(ModContent.BuffType<MagiBurnBuff>(), StandLevels.MagiBurnTicks, true);
		if (send) Net.SendBurn(n.whoAmI, dmg, owner);
	}

	public override void PostAI(NPC npc)
	{
		if (Ticks <= 0) return;
		if (--Ticks <= 0) { Damage = 0; Owner = -1; return; }
		if (++Sec >= 60)
		{
			Sec = 0;
			if (Owner == Main.myPlayer && Owner >= 0 && Main.player[Owner].active && !Main.player[Owner].dead) BurnHit(npc, Main.player[Owner]);
		}
		if (Main.dedServ) return;
		if (Main.rand.NextBool(3))
		{
			Vector2 at = new(Main.rand.NextFloat(npc.Left.X, npc.Right.X), Main.rand.NextFloat(npc.Top.Y + npc.height * 0.3f, npc.Bottom.Y));
			Dust d = MagiFx.D(at, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), -Main.rand.NextFloat(1.2f, 2.6f)), default, Main.rand.NextFloat(1.1f, 1.7f));
			d.fadeIn = 0.3f;
		}
		if (Main.rand.NextBool(9))
			MagiFx.D(npc.Center + Main.rand.NextVector2Circular(npc.width * 0.5f, npc.height * 0.5f), DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -Main.rand.NextFloat(1f, 2f)), MagiFx.Heat(Main.rand.NextFloat(0.5f)), 0.6f);
		Lighting.AddLight(npc.Center, 0.45f, 0.2f, 0.05f);
	}

	void BurnHit(NPC npc, Player o)
	{
		if (!MagiFx.Enemy(npc) || Damage <= 0) return;
		var mods = npc.GetIncomingStrikeModifiers(DamageClass.Magic, 0);
		mods.DefenseEffectiveness *= 0f;
		mods.DisableCrit();
		mods.Knockback *= 0f;
		var hit = mods.ToHitInfo(Damage, false, 0f, false, o.luck);
		var snd = npc.HitSound;
		npc.HitSound = null;
		Striking = true;
		try { DamageColor.Strike(o, npc, hit); }
		finally { Striking = false; npc.HitSound = snd; }
		if (Main.dedServ) return;
		for (int i = 0; i < 6; i++)
			MagiFx.D(npc.Center + Main.rand.NextVector2Circular(npc.width * 0.4f, npc.height * 0.4f), DustID.Torch, Main.rand.NextVector2Circular(2f, 2f) + new Vector2(0f, -1.5f), default, 1.6f);
	}

	public override void PostDraw(NPC npc, SpriteBatch sb, Vector2 screenPos, Color drawColor)
	{
		if (Ticks <= 0) return;
		Texture2D ic = ModContent.Request<Texture2D>("TBARX/Assets/Stands/MagiciansRed/MagiBurn").Value;
		float a = Math.Min(1f, Ticks / 30f);
		float pulse = 1f + 0.08f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 8f + npc.whoAmI);
		bool bleed = npc.GetGlobalNPC<KcBleed>().Ticks > 0;
		Vector2 at = new Vector2(npc.Center.X - (bleed ? 14f : 0f), npc.Top.Y - 18f + npc.gfxOffY) - screenPos;
		Color glow = new Color(255, 120, 30, 0) * (0.5f * a);
		sb.Draw(ic, at, null, glow, 0f, ic.Size() / 2f, 0.7f * pulse * 1.25f, SpriteEffects.None, 0f);
		sb.Draw(ic, at, null, Color.White * a, 0f, ic.Size() / 2f, 0.7f * pulse, SpriteEffects.None, 0f);
	}

	public override void DrawEffects(NPC npc, ref Color drawColor)
	{
		if (Ticks <= 0) return;
		drawColor = Color.Lerp(drawColor, new Color(255, 150, 80, drawColor.A), 0.25f);
	}
}

public class MagiBurnBuff : ModBuff
{
	public override string Texture => "TBARX/Assets/Stands/MagiciansRed/MagiBurn";
	public override void SetStaticDefaults() { Main.debuff[Type] = true; Main.buffNoSave[Type] = true; }
}

public class MagiPassive : ModPlayer
{
	public bool Active
	{
		get { var sp = Player.GetModPlayer<StandPlayer>(); return sp.Stand == StandId.MagiciansRed && sp.Summoned && !Player.dead; }
	}

	public bool FlameFlight => Player.GetModPlayer<StandPlayer>().GetStandMinion() is StandMinion m && m.FlameFlight;

	public override void PostUpdateEquips()
	{
		if (!FlameFlight) return;
		if (Player.wingsLogic > 0 && Player.wingTimeMax > 0) Player.wingTime = Player.wingTimeMax;
		Player.noFallDmg = true;
	}

	public override void PostUpdateRunSpeeds()
	{
		if (!FlameFlight || Player.mount?.Active == true) return;
		if (!Player.controlDown) Player.maxFallSpeed = Math.Min(Player.maxFallSpeed, 1.6f);
		bool wings = Player.wingsLogic > 0 && Player.wingTimeMax > 0;
		if (!wings && Player.controlJump && Player.velocity.Y > -MagiRise)
			Player.velocity.Y = Math.Max(-MagiRise, Player.velocity.Y - 0.75f);
	}

	const float MagiRise = 2.6f;

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
	{
		if (Player.whoAmI != Main.myPlayer || !Active || !hit.DamageType.CountsAsClass(DamageClass.Magic)) return;
		if (MagiBurn.Striking) return;
		MagiBurn.Apply(target, MagiBurn.DamageFor(Player), Player.whoAmI);
	}
}

public class MagiFireball : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/MagiciansRed/MRFireball";
	const int RiseTicks = 24;
	bool Breath => Projectile.ai[0] == 1f;
	int Phase { get => (int)Projectile.ai[1]; set => Projectile.ai[1] = value; }

	public override void SetStaticDefaults()
	{
		Main.projFrames[Type] = 5;
		ProjectileID.Sets.TrailCacheLength[Type] = 8;
		ProjectileID.Sets.TrailingMode[Type] = 2;
	}

	public override void SetDefaults()
	{
		Projectile.width = 16;
		Projectile.height = 16;
		Projectile.friendly = false;
		Projectile.DamageType = DamageClass.Magic;
		Projectile.penetrate = -1;
		Projectile.timeLeft = 200;
		Projectile.tileCollide = false;
		Projectile.ignoreWater = true;
	}

	public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
	{
		if (Breath) { Projectile.tileCollide = true; Projectile.timeLeft = Math.Max(10, (int)Projectile.ai[2]); }
		Projectile.localAI[1] = Main.rand.NextFloat(MathHelper.TwoPi);
	}

	int Level => Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level;

	public override void AI()
	{
		float t = ++Projectile.localAI[0];
		if (++Projectile.frameCounter >= 4) { Projectile.frameCounter = 0; Projectile.frame = (Projectile.frame + 1) % 5; }
		if (Breath) Projectile.tileCollide = true;
		Projectile.rotation = Projectile.velocity.ToRotation() - MathHelper.PiOver2;
		if (!Breath && Phase == 0)
		{
			Projectile.velocity.X *= 0.965f;
			Projectile.velocity.Y = -(0.8f + 0.22f * (float)Math.Exp(t / 8f));
			if (t >= RiseTicks) Relaunch();
		}
		if (!Breath && Phase == 1 && Projectile.localAI[2] == 0f) { Projectile.tileCollide = true; RelaunchFx(); }
		Lighting.AddLight(Projectile.Center, Breath ? new Vector3(0.6f, 0.3f, 0.08f) : new Vector3(0.9f, 0.45f, 0.1f));
		if (Projectile.owner == Main.myPlayer && t > 2)
		{
			Rectangle hb = Projectile.Hitbox; hb.Inflate(6, 6);
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (MagiFx.Enemy(n) && n.Hitbox.Intersects(hb) && (n.CanBeChasedBy(Projectile) || n.type == NPCID.TargetDummy)) { Projectile.Kill(); return; }
			}
		}
		if (Main.dedServ) return;
		if (Main.rand.NextBool(Breath ? 2 : 1))
		{
			Dust d = MagiFx.D(Projectile.Center + Main.rand.NextVector2Circular(4f, 4f), DustID.Torch, -Projectile.velocity * Main.rand.NextFloat(0.1f, 0.3f) + new Vector2(0f, -0.5f), default, Breath ? Main.rand.NextFloat(1.4f, 2.2f) : Main.rand.NextFloat(1.2f, 1.8f));
			d.fadeIn = 0.4f;
		}
		if (Main.rand.NextBool(7))
			MagiFx.D(Projectile.Center, DustID.FireworksRGB, Projectile.velocity.RotatedByRandom(0.6f) * 0.08f, MagiFx.Heat(Main.rand.NextFloat(0.4f)), 0.55f);
	}

	void Relaunch()
	{
		Phase = 1;
		Projectile.tileCollide = true;
		float range = (StandLevels.RangeTiles(Level, MagiciansRedStand.Data.MaxRangeTiles, MagiciansRedStand.Data.MinRangeTiles) + 10f) * 16f;
		NPC n = MagiFx.Nearest(Projectile.Center, range, Projectile);
		const float speed = 15f;
		if (n != null)
		{
			float tt = Vector2.Distance(Projectile.Center, n.Center) / speed;
			Vector2 aim = n.Center + n.velocity * tt * 0.8f - Projectile.Center;
			Projectile.velocity = aim.SafeNormalize(Vector2.UnitX) * speed;
		}
		else Projectile.velocity = new Vector2(Math.Sign(Projectile.velocity.X == 0 ? 1 : Projectile.velocity.X) * 12f, 3f);
		if (Projectile.owner == Main.myPlayer) Projectile.netUpdate = true;
		RelaunchFx();
	}

	void RelaunchFx()
	{
		Projectile.localAI[2] = 1f;
		if (Main.dedServ) return;
		MagiBooms.Add(Projectile.Center, 34f, 0.6f);
		for (int i = 0; i < 12; i++)
		{
			Vector2 v = (i / 12f * MathHelper.TwoPi).ToRotationVector2() * 2.8f;
			MagiFx.D(Projectile.Center, DustID.FireworksRGB, v, MagiFx.Heat(0.2f), 0.9f);
		}
		SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.35f, Pitch = 0.3f, MaxInstances = 4 }, Projectile.Center);
	}

	public override bool OnTileCollide(Vector2 oldVelocity) => true;

	public override void OnKill(int timeLeft)
	{
		Player o = Main.player[Projectile.owner];
		float r = (Breath ? StandLevels.MagiBreathBlastTiles(Level) : StandLevels.MagiBlastTiles(Level)) * 16f;
		if (Projectile.owner == Main.myPlayer)
			MagiFx.Blast(o, Projectile.Center, r, r, Projectile.damage, Breath ? 0.5f : 0.8f, Breath ? StandLevels.ArmorPen(Level) : 0);
		MagiFx.Explosion(Projectile.Center, r, Breath ? 0.55f : 1f);
		MagiFx.BoomSound(Projectile.Center, Breath ? 0.22f : 0.42f, Breath ? 5 : 2);
	}

	public override bool PreDraw(ref Color lightColor)
	{
		Texture2D t = TextureAssets.Projectile[Type].Value;
		int fh = t.Height / 5;
		Rectangle src = new(0, Projectile.frame * fh, t.Width, fh);
		Vector2 org = new(t.Width / 2f, fh * 0.72f);
		float sc = Breath ? 0.85f : 1.1f;
		Texture2D soft = MagiFx.Soft;
		for (int k = Projectile.oldPos.Length - 1; k >= 1; k--)
		{
			if (Projectile.oldPos[k] == Vector2.Zero) continue;
			float f = 1f - k / (float)Projectile.oldPos.Length;
			Color tc = MagiFx.Heat(1f - f) * (0.45f * f); tc.A = 0;
			Main.EntitySpriteDraw(t, Projectile.oldPos[k] + Projectile.Size / 2f - Main.screenPosition, src, tc, Projectile.oldRot[k], org, sc * (0.6f + 0.5f * f), SpriteEffects.None, 0);
		}
		Vector2 pos = Projectile.Center - Main.screenPosition;
		float pulse = 0.5f + 0.5f * (float)Math.Sin(Projectile.localAI[0] * 0.4f + Projectile.localAI[1]);
		Color halo = MagiFx.Fire * (0.4f + 0.2f * pulse); halo.A = 0;
		Main.EntitySpriteDraw(soft, pos, null, halo, 0f, soft.Size() / 2f, (Breath ? 34f : 48f) / soft.Width * (1f + 0.15f * pulse), SpriteEffects.None, 0);
		Color glow = MagiFx.Hot * 0.6f; glow.A = 0;
		Main.EntitySpriteDraw(t, pos, src, glow, Projectile.rotation, org, sc * 1.35f, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(t, pos, src, Color.White, Projectile.rotation, org, sc, SpriteEffects.None, 0);
		Color core = Color.White * 0.7f; core.A = 0;
		Main.EntitySpriteDraw(soft, pos, null, core, 0f, soft.Size() / 2f, (Breath ? 10f : 14f) / soft.Width, SpriteEffects.None, 0);
		return false;
	}
}

public class MagiFalcon : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/MagiciansRed/MRFalcon";
	const int SlowTicks = 54;

	public override void SetStaticDefaults()
	{
		Main.projFrames[Type] = 9;
		ProjectileID.Sets.TrailCacheLength[Type] = 10;
		ProjectileID.Sets.TrailingMode[Type] = 2;
	}

	public override void SetDefaults()
	{
		Projectile.width = 40;
		Projectile.height = 40;
		Projectile.friendly = false;
		Projectile.DamageType = DamageClass.Magic;
		Projectile.penetrate = -1;
		Projectile.timeLeft = 300;
		Projectile.tileCollide = false;
		Projectile.ignoreWater = true;
		Projectile.netImportant = true;
	}

	int Level => Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level;

	NPC Target
	{
		get
		{
			int i = (int)Projectile.ai[0];
			return i >= 0 && i < Main.maxNPCs && Main.npc[i].active && Main.npc[i].CanBeChasedBy(Projectile) ? Main.npc[i] : null;
		}
	}

	public override void AI()
	{
		float t = ++Projectile.localAI[0];
		bool fast = t > SlowTicks;
		NPC tg = Target;
		if (tg == null && Projectile.owner == Main.myPlayer && (int)t % 10 == 0)
		{
			NPC n = MagiFx.Nearest(Projectile.Center, 1400f, Projectile);
			if (n != null) { Projectile.ai[0] = n.whoAmI; Projectile.netUpdate = true; tg = n; }
		}
		Vector2 dir = tg != null ? (tg.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) : Projectile.velocity.SafeNormalize(Vector2.UnitX);
		if (!fast)
		{
			Projectile.frame = Math.Min(8, (int)(t / 6f));
			Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * 2.6f, 0.05f);
			if ((int)t == SlowTicks) Burst(dir);
		}
		else
		{
			Projectile.frame = 8;
			Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * 24f, tg != null ? 0.14f : 0.05f);
		}
		Lighting.AddLight(Projectile.Center, new Vector3(1.1f, 0.55f, 0.15f) * (fast ? 1.3f : 0.9f));
		if (Projectile.owner == Main.myPlayer && t > 6)
		{
			Rectangle hb = Projectile.Hitbox; hb.Inflate(10, 10);
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (MagiFx.Enemy(n) && n.Hitbox.Intersects(hb) && (n.CanBeChasedBy(Projectile) || n.type == NPCID.TargetDummy)) { Projectile.Kill(); return; }
			}
		}
		if (Main.dedServ) return;
		int n2 = fast ? 3 : 1;
		for (int i = 0; i < n2; i++)
		{
			Dust d = MagiFx.D(Projectile.Center + Main.rand.NextVector2Circular(22f, 14f), DustID.Torch, -Projectile.velocity * Main.rand.NextFloat(0.1f, 0.25f) + new Vector2(0f, -0.6f), default, Main.rand.NextFloat(1.4f, 2.3f));
			d.fadeIn = 0.5f;
		}
		if (Main.rand.NextBool(fast ? 2 : 5))
			MagiFx.D(Projectile.Center + Main.rand.NextVector2Circular(30f, 20f), DustID.FireworksRGB, -Projectile.velocity * 0.1f + Main.rand.NextVector2Circular(1f, 1f), MagiFx.Heat(Main.rand.NextFloat(0.5f)), 0.8f);
	}

	void Burst(Vector2 dir)
	{
		Projectile.velocity = dir * 12f;
		if (Projectile.owner == Main.myPlayer) Projectile.netUpdate = true;
		if (Main.dedServ) return;
		MagiBooms.Add(Projectile.Center, 90f, 1f);
		for (int i = 0; i < 28; i++)
		{
			Vector2 v = (i / 28f * MathHelper.TwoPi).ToRotationVector2() * Main.rand.NextFloat(4f, 6.5f);
			MagiFx.D(Projectile.Center, DustID.FireworksRGB, v, MagiFx.Heat(Main.rand.NextFloat(0.4f)), 1.1f);
			if (i % 2 == 0) MagiFx.D(Projectile.Center, DustID.Torch, v * 0.8f, default, 2f);
		}
		SoundEngine.PlaySound(SoundID.DD2_BetsyFireballShot with { Volume = 0.7f, Pitch = -0.1f }, Projectile.Center);
	}

	public override void OnKill(int timeLeft)
	{
		float r = StandLevels.MagiFalconBlastTiles(Level) * 16f;
		if (Projectile.owner == Main.myPlayer)
		{
			MagiFx.Blast(Main.player[Projectile.owner], Projectile.Center, r, r, Projectile.damage, 3f);
		}
		MagiFx.Explosion(Projectile.Center, r, 1.6f);
		MagiFx.Explosion(Projectile.Center + Main.rand.NextVector2Circular(r * 0.3f, r * 0.3f), r * 0.6f, 0.8f);
		if (Main.dedServ) return;
		SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.8f, Pitch = -0.2f }, Projectile.Center);
		SoundEngine.PlaySound(SoundID.DD2_BetsyFireballImpact with { Volume = 0.9f }, Projectile.Center);
		for (int i = 0; i < 24; i++)
			MagiFx.D(Projectile.Center, DustID.InfernoFork, Main.rand.NextVector2Circular(9f, 9f), default, Main.rand.NextFloat(1.2f, 1.8f));
	}

	public override bool PreDraw(ref Color lightColor)
	{
		Texture2D t = TextureAssets.Projectile[Type].Value;
		int fh = t.Height / 9;
		Rectangle src = new(0, Projectile.frame * fh, t.Width, fh);
		Vector2 org = new(t.Width / 2f, fh / 2f);
		bool right = Projectile.velocity.X > 0f;
		float ang = Projectile.velocity.ToRotation();
		float rot = right ? ang : ang - MathHelper.Pi;
		bool fast = Projectile.localAI[0] > SlowTicks;
		if (!fast) rot = MathHelper.WrapAngle(rot) * 0.5f;
		SpriteEffects fx = right ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
		Texture2D soft = MagiFx.Soft;
		Vector2 pos = Projectile.Center - Main.screenPosition;
		float pulse = 0.5f + 0.5f * (float)Math.Sin(Projectile.localAI[0] * 0.3f);
		Color halo = MagiFx.Fire * (fast ? 0.55f : 0.35f + 0.15f * pulse); halo.A = 0;
		Main.EntitySpriteDraw(soft, pos, null, halo, 0f, soft.Size() / 2f, (fast ? 190f : 140f) / soft.Width, SpriteEffects.None, 0);
		for (int k = Projectile.oldPos.Length - 1; k >= 1; k -= fast ? 1 : 2)
		{
			if (Projectile.oldPos[k] == Vector2.Zero) continue;
			float f = 1f - k / (float)Projectile.oldPos.Length;
			Color tc = MagiFx.Heat(1f - f) * ((fast ? 0.5f : 0.25f) * f); tc.A = 0;
			Main.EntitySpriteDraw(t, Projectile.oldPos[k] + Projectile.Size / 2f - Main.screenPosition, src, tc, rot, org, 0.8f + 0.2f * f, fx, 0);
		}
		Color glow = MagiFx.Hot * (0.35f + 0.2f * pulse); glow.A = 0;
		for (int i = 0; i < 4; i++)
			Main.EntitySpriteDraw(t, pos + new Vector2(3f, 0f).RotatedBy(MathHelper.PiOver2 * i + Projectile.localAI[0] * 0.1f), src, glow, rot, org, 1f, fx, 0);
		Main.EntitySpriteDraw(t, pos, src, Color.White, rot, org, 1f, fx, 0);
		return false;
	}
}

public class MagiCross : ModProjectile
{
	public override string Texture => "TBARX/Assets/Stands/MagiciansRed/MRCrossFire";
	static int Life => StandLevels.Ticks(StandLevels.MagiCrossSeconds);
	const int Fade = 30;

	public override void SetStaticDefaults() { Main.projFrames[Type] = 8; }

	public override void SetDefaults()
	{
		Projectile.width = 20;
		Projectile.height = 20;
		Projectile.friendly = false;
		Projectile.DamageType = DamageClass.Magic;
		Projectile.penetrate = -1;
		Projectile.timeLeft = Life + Fade;
		Projectile.tileCollide = false;
		Projectile.ignoreWater = true;
		Projectile.netImportant = true;
		Projectile.hide = true;
	}

	public override bool ShouldUpdatePosition() => false;
	public override bool? CanDamage() => false;

	public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs, List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI) => overPlayers.Add(index);

	int Level => Main.player[Projectile.owner].GetModPlayer<StandPlayer>().Level;
	float CrossScale => StandLevels.MagiCrossScale(Level);
	float CrossW => 50f * CrossScale;
	float CrossH => 83f * CrossScale;
	float AreaRx => CrossW * 0.85f;
	float AreaRy => CrossH * 0.62f;
	Vector2 C => Projectile.Center - new Vector2(0f, CrossH * 0.5f - 3f * CrossScale);
	Vector2 BlastCenter => C + new Vector2(0f, CrossH * 0.1f);
	float BlastRy => CrossH * 0.7f;
	Vector2 FieldCenter => Projectile.Center - new Vector2(0f, CrossH * 0.05f);
	float FieldRy => CrossH * 0.38f;

	public override void AI()
	{
		float t = ++Projectile.localAI[0];
		Player o = Main.player[Projectile.owner];
		if (t == 1f) Explode(o);
		if (!Main.dedServ && t > 10 && t < Life - 20 && (int)t % 14 == 0)
		{
			Vector2 at = C + new Vector2(Main.rand.NextFloat(-0.5f, 0.5f) * CrossW, Main.rand.NextFloat(-0.45f, 0.2f) * CrossH);
			MagiBooms.Add(at, CrossW * 0.35f, 0.7f, true);
			for (int i = 0; i < 8; i++)
				MagiFx.D(at, DustID.FireworksRGB, Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 5f), MagiFx.Heat(Main.rand.NextFloat(0.5f)), 0.9f);
		}
		if (!Main.dedServ && t < Life && Main.rand.NextBool(2))
		{
			Vector2 at = Projectile.Center + new Vector2(Main.rand.NextFloat(-0.8f, 0.8f) * AreaRx, Main.rand.NextFloat(0f, CrossH * 0.3f));
			MagiFx.D(at, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.5f, 0.5f), -Main.rand.NextFloat(0.5f, 2f)), default, Main.rand.NextFloat(1.2f, 1.9f)).fadeIn = 0.4f;
		}
		if ((int)t % 20 == 0 && t < Life && Projectile.owner == Main.myPlayer)
		{
			int field = Math.Max(1, (int)Math.Round(Projectile.damage / StandLevels.MagiCrossMult * StandLevels.MagiFieldMult));
			MagiFx.Blast(o, FieldCenter, AreaRx * 0.9f, FieldRy, field, 0f, 0, 4f);
		}
		float life = Math.Clamp((Life + Fade - t) / Fade, 0f, 1f);
		Lighting.AddLight(C, new Vector3(2f, 1f, 0.3f) * life);
		Lighting.AddLight(C + new Vector2(0f, -CrossH * 0.35f), new Vector3(1.5f, 0.7f, 0.2f) * life);
		Lighting.AddLight(C + new Vector2(0f, CrossH * 0.35f), new Vector3(1.5f, 0.7f, 0.2f) * life);
		if (Main.dedServ) return;
		if (t < Life)
		{
			for (int i = 0; i < 3; i++)
			{
				Vector2 at = C + new Vector2(Main.rand.NextFloat(-0.15f, 0.15f) * CrossW, Main.rand.NextFloat(-0.5f, 0.5f) * CrossH);
				if (Main.rand.NextBool(3)) at = C + new Vector2(Main.rand.NextFloat(-0.5f, 0.5f) * CrossW, Main.rand.NextFloat(-0.25f, -0.1f) * CrossH);
				MagiFx.D(at, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -Main.rand.NextFloat(1.5f, 4f)), default, Main.rand.NextFloat(1.6f, 2.6f)).fadeIn = 0.5f;
			}
			Vector2 g = new(C.X + Main.rand.NextFloat(-1f, 1f) * CrossW * 0.6f, GroundY(C.X));
			MagiFx.D(g, DustID.Torch, new Vector2(0f, -Main.rand.NextFloat(1f, 3f)), default, Main.rand.NextFloat(1.4f, 2.2f));
			for (int i = 0; i < 4; i++)
			{
				float bx = Projectile.Center.X + Main.rand.NextFloat(-1f, 1f) * CrossW * 0.85f;
				Vector2 bp = new(bx, GroundY(bx) - Main.rand.NextFloat(0f, CrossH * 0.18f));
				MagiFx.D(bp, DustID.Torch, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -Main.rand.NextFloat(2f, 4.5f)), default, Main.rand.NextFloat(1.8f, 2.8f)).fadeIn = 0.6f;
			}
			if (Main.rand.NextBool(2))
			{
				float bx = Projectile.Center.X + Main.rand.NextFloat(-1f, 1f) * CrossW * 0.8f;
				MagiFx.D(new Vector2(bx, GroundY(bx) - 4f), DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-1f, 1f), -Main.rand.NextFloat(2f, 5f)), MagiFx.Heat(Main.rand.NextFloat()), Main.rand.NextFloat(0.6f, 1f));
			}
			float k = 1f - t / Life;
			if (Main.rand.NextFloat() < 0.9f * k)
			{
				Vector2 at = C + new Vector2(Main.rand.NextFloat(-1.3f, 1.3f) * AreaRx, Main.rand.NextFloat(-0.2f, 0.75f) * CrossH);
				MagiFx.D(at, DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-1f, 1f), -Main.rand.NextFloat(2f, 5f)), MagiFx.Heat(Main.rand.NextFloat()), Main.rand.NextFloat(0.6f, 1.1f));
			}
		}
	}

	float GroundY(float x) => Projectile.Center.Y;

	void Explode(Player o)
	{
		if (Projectile.owner == Main.myPlayer)
			MagiFx.Blast(o, BlastCenter, AreaRx, BlastRy, Projectile.damage, 10f, 0, 4f);
		if (Main.dedServ) return;
		var kit = MagiciansRedStand.Data;
		StandSounds.Play(new SoundStyle(kit.SndCrossExplosion) { Volume = kit.VolCrossExplosion }, C);
		MagiBooms.Add(C, Math.Max(AreaRx, AreaRy) * 1.25f, 2f, true);
		MagiBooms.Add(C + new Vector2(0f, -CrossH * 0.3f), AreaRx, 1.2f, true);
		MagiBooms.Add(C + new Vector2(0f, CrossH * 0.3f), AreaRx, 1.2f, true);
		for (int i = 0; i < 9; i++)
			MagiFx.Explosion(C + new Vector2(Main.rand.NextFloat(-1f, 1f) * AreaRx, Main.rand.NextFloat(-1f, 1f) * AreaRy) * 0.8f, Main.rand.NextFloat(50f, 110f), 0.8f);
		for (int i = 0; i < 80; i++)
		{
			Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(6f, 16f) * new Vector2(1f, 1.2f);
			MagiFx.D(C, i % 3 == 0 ? DustID.InfernoFork : DustID.FireworksRGB, v, MagiFx.Heat(Main.rand.NextFloat()), Main.rand.NextFloat(1f, 1.8f));
		}
		Main.instance.CameraModifiers.Add(new Terraria.Graphics.CameraModifiers.PunchCameraModifier(C, Main.rand.NextVector2Unit(), 14f, 8f, 40, 2600f, "TBARX_MRCross"));
		SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f, Pitch = -0.5f }, C);
	}

	public override bool PreDraw(ref Color lightColor)
	{
		MagiBooms.DrawFront();
		float t = Projectile.localAI[0];
		float life = Math.Clamp((Life + Fade - t) / Fade, 0f, 1f);
		Texture2D soft = MagiFx.Soft, ring = MagiFx.Ring;
		Vector2 c = C - Main.screenPosition;
		if (t < 24f && Vector2.Distance(Main.LocalPlayer.Center, C) < 2400f)
		{
			float f = 1f - t / 24f;
			Texture2D px = TextureAssets.MagicPixel.Value;
			Color fl = Color.Lerp(new Color(255, 240, 200), new Color(255, 120, 40), 1f - f) * (0.55f * f * f); fl.A = 0;
			Main.EntitySpriteDraw(px, new Vector2(-Main.screenWidth, -Main.screenHeight), new Rectangle(0, 0, 1, 1), fl, 0f, Vector2.Zero, new Vector2(Main.screenWidth * 3f, Main.screenHeight * 3f), SpriteEffects.None, 0);
		}
		float pulse = 0.5f + 0.5f * (float)Math.Sin(t * 0.15f);
		Color bloom = MagiFx.Fire * (0.45f * life * (0.8f + 0.2f * pulse)); bloom.A = 0;
		Main.EntitySpriteDraw(soft, c, null, bloom, 0f, soft.Size() / 2f, new Vector2(AreaRx * 2.4f, AreaRy * 2.2f) / soft.Width, SpriteEffects.None, 0);
		Color ground = new Color(255, 90, 20) * (0.5f * life); ground.A = 0;
		Vector2 g = new Vector2(C.X, GroundY(C.X)) - Main.screenPosition;
		Main.EntitySpriteDraw(soft, g, null, ground, 0f, soft.Size() / 2f, new Vector2(CrossW * 1.6f, 60f) / soft.Width, SpriteEffects.None, 0);
		for (int k = 0; k < 2; k++)
		{
			float p = (t - k * 8f) / 42f;
			if (p <= 0f || p >= 1f) continue;
			float s = (float)Math.Sqrt(p);
			Color rc = MagiFx.Heat(p) * (0.9f * (1f - p)); rc.A = 0;
			Main.EntitySpriteDraw(ring, c, null, rc, 0f, ring.Size() / 2f, new Vector2(AreaRx, AreaRy) * (0.4f + 1.1f * s) * 2f / ring.Width, SpriteEffects.None, 0);
		}
		Texture2D tex = TextureAssets.Projectile[Type].Value;
		int fh = tex.Height / 8;
		Rectangle cs = new(0, ((int)(t / 5f) % 8) * fh, tex.Width, fh);
		float rise = t < 12f ? (float)Math.Sin(t / 12f * MathHelper.PiOver2) * 1.12f : t < 20f ? MathHelper.Lerp(1.12f, 1f, (t - 12f) / 8f) : 1f;
		float wide = t < 12f ? MathHelper.Lerp(0.55f, 1f, t / 12f) : 1f;
		Vector2 sc = new Vector2(CrossScale * wide, CrossScale * rise);
		Vector2 org = new(tex.Width / 2f, fh - 3f);
		Vector2 b = Projectile.Center - Main.screenPosition;
		Color hot = Color.Lerp(Color.White, MagiFx.Hot, Math.Min(1f, t / 20f)) * (0.55f * life); hot.A = 0;
		for (int i = 0; i < 4; i++)
			Main.EntitySpriteDraw(tex, b + new Vector2(4f + 3f * pulse, 0f).RotatedBy(MathHelper.PiOver2 * i + t * 0.05f), cs, hot, 0f, org, sc, SpriteEffects.None, 0);
		Main.EntitySpriteDraw(tex, b, cs, Color.White * life, 0f, org, sc, SpriteEffects.None, 0);
		if (t < 16f)
		{
			Color w = Color.White * (1f - t / 16f); w.A = 0;
			Main.EntitySpriteDraw(tex, b, cs, w, 0f, org, sc * 1.04f, SpriteEffects.None, 0);
		}
		{
			Texture2D ft = ModContent.Request<Texture2D>("TBARX/Assets/Stands/MagiciansRed/MRFirePillar").Value;
			int fh2 = ft.Height / 11;
			const int cycle = 46;
			int slots = 8 + (int)(6 * StandLevels.Frac(Level));
			for (int i = 0; i < slots; i++)
			{
				float lt = t - 8f - i * (cycle / (float)slots);
				if (lt < 0f || t > Life + Fade - 4) continue;
				int n = (int)(lt / cycle);
				float fph = lt - n * cycle;
				int fr = Math.Min(10, (int)(fph / 4f));
				if (fr >= 10 || t > Life && n > 0 && fph < 2f) continue;
				var rng = new Terraria.Utilities.UnifiedRandom(Projectile.identity * 7919 + i * 131 + n * 977);
				float ux = rng.NextFloat(0.22f, 1f) * (rng.NextBool() ? 1f : -1f);
				float uy = rng.NextFloat(-0.6f, 1.15f);
				float sz = rng.NextFloat(0.5f, 1f);
				Rectangle src = new(0, fr * fh2, ft.Width, fh2);
				Vector2 at = C + new Vector2(ux * AreaRx * 0.8f, uy * CrossH * 0.5f) - Main.screenPosition;
				float s4 = CrossScale * 0.2f * sz;
				SpriteEffects fx = rng.NextBool() ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
				Color fg = MagiFx.Fire * (0.35f * life); fg.A = 0;
				Main.EntitySpriteDraw(soft, at + new Vector2(0f, -40f * s4), null, fg, 0f, soft.Size() / 2f, new Vector2(60f, 110f) * s4 / soft.Width, SpriteEffects.None, 0);
				Main.EntitySpriteDraw(ft, at, src, Color.White * life, 0f, new Vector2(ft.Width / 2f, fh2), s4, fx, 0);
				Color fa = MagiFx.Hot * (0.3f * life); fa.A = 0;
				Main.EntitySpriteDraw(ft, at, src, fa, 0f, new Vector2(ft.Width / 2f, fh2), s4 * 1.08f, fx, 0);
			}
		}
		{
			Texture2D bt = ModContent.Request<Texture2D>("TBARX/Assets/Stands/MagiciansRed/MRFirePillar").Value;
			int bh = bt.Height / 11;
			float grow = Math.Min(1f, t / 14f);
			float bs = CrossScale * 0.2f;
			const int slots = 15;
			bool air = true;
			float drop = air ? CrossH * 0.11f : 0f;
			if (air)
			{
				const int under = 9;
				for (int i = 0; i < under; i++)
				{
					float u = i / (float)(under - 1) * 2f - 1f;
					float round = (float)Math.Sqrt(Math.Max(0f, 1f - u * u));
					int fr = 3 + (int)((t / 5f + i * 2.3f) % 3f);
					Rectangle src = new(0, fr * bh, bt.Width, bh);
					float x = Projectile.Center.X + u * CrossW * 0.5f;
					Vector2 at = new Vector2(x, GroundY(x) + drop * round - 2f) - Main.screenPosition;
					float s3 = bs * 0.55f * (0.55f + 0.45f * round) * grow;
					Color ug = MagiFx.Fire * (0.4f * life); ug.A = 0;
					Main.EntitySpriteDraw(soft, at + new Vector2(0f, 30f * s3), null, ug, 0f, soft.Size() / 2f, new Vector2(70f, 90f) * s3 / soft.Width, SpriteEffects.None, 0);
					Main.EntitySpriteDraw(bt, at, src, Color.White * life, 0f, new Vector2(bt.Width / 2f, bh), s3, SpriteEffects.FlipVertically | (i % 2 == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally), 0);
				}
			}
			for (int i = 0; i < slots; i++)
			{
				float u = i / (float)(slots - 1) * 2f - 1f;
				float edge = 1f - Math.Abs(u) * 0.4f;
				int fr = 2 + (int)((t / 5f + i * 1.7f) % 5f);
				Rectangle src = new(0, fr * bh, bt.Width, bh);
				float x = Projectile.Center.X + u * CrossW * 0.6f;
				float round = (float)Math.Sqrt(Math.Max(0f, 1f - u * u));
				Vector2 at = new Vector2(x, GroundY(x) + 6f + drop * round) - Main.screenPosition;
				float s2 = bs * edge * grow * (0.9f + 0.15f * (float)Math.Sin(t * 0.2f + i));
				SpriteEffects fx = i % 2 == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
				Color bg = MagiFx.Fire * (0.45f * life); bg.A = 0;
				Main.EntitySpriteDraw(soft, at + new Vector2(0f, -45f * s2), null, bg, 0f, soft.Size() / 2f, new Vector2(70f, 120f) * s2 / soft.Width, SpriteEffects.None, 0);
				Main.EntitySpriteDraw(bt, at, src, Color.White * life, 0f, new Vector2(bt.Width / 2f, bh), s2, fx, 0);
				Color ba = MagiFx.Hot * (0.35f * life); ba.A = 0;
				Main.EntitySpriteDraw(bt, at, src, ba, 0f, new Vector2(bt.Width / 2f, bh), s2 * 1.08f, fx, 0);
			}
		}
		{
			float open = Math.Min(1f, t / 18f);
			for (int k = 0; k < 10; k++)
			{
				float fph = ((t * 0.018f) + k * 0.137f) % 1f;
				float x = ((k * 0.618f) % 1f * 2f - 1f) * CrossW * 0.55f;
				Vector2 at = Projectile.Center + new Vector2(x, -fph * CrossH * 1.05f) - Main.screenPosition;
				float a = (float)Math.Sin(fph * MathHelper.Pi) * life * open;
				Color lc = MagiFx.Heat(fph) * (0.45f * a); lc.A = 0;
				Main.EntitySpriteDraw(soft, at, null, lc, 0f, soft.Size() / 2f, new Vector2(14f, 46f) * (0.6f + CrossScale * 0.12f) / soft.Width, SpriteEffects.None, 0);
			}
		}
		return false;
	}
}
