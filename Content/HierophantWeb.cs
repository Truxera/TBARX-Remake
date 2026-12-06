using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Content;

public class HierophantWeb : ModSystem
{
	sealed class Seg { public Vector2 A, B; public float Dist; public int Variant; public float Phase; public bool Broken; }
	sealed class Web
	{
		public int Owner, Id, Age, Damage;
		public DamageClass Cls;
		public Vector2 Center;
		public float Radius;
		public List<Seg> Segs = new();
		public int Life => StandLevels.Ticks(StandLevels.SplashSeconds);
	}

	static readonly List<Web> webs = new();
	const int ExpandTicks = 26;
	const int FadeTicks = 50;
	const float WebKnockback = 5f;

	static int nextId;

	public static void Spawn(int owner, Vector2 center, int level, int damage, DamageClass cls)
	{
		int seed = Main.rand.Next(), id = ++nextId;
		Build(owner, id, center, level, damage, cls, seed);
		if (Net.MP)
		{
			var p = Net.Packet(Msg.WebSpawn);
			p.Write((byte)owner); p.Write(id); p.WriteVector2(center); p.Write((byte)level); p.Write(seed);
			p.Send();
		}
	}

	public static void ReadSpawn(System.IO.BinaryReader r, int from)
	{
		byte owner = r.ReadByte(); int id = r.ReadInt32(); Vector2 c = r.ReadVector2(); byte level = r.ReadByte(); int seed = r.ReadInt32();
		if (Net.Server) { var p = Net.Packet(Msg.WebSpawn); p.Write(owner); p.Write(id); p.WriteVector2(c); p.Write(level); p.Write(seed); p.Send(-1, from); return; }
		Build(owner, id, c, level, 0, DamageClass.Ranged, seed);
	}

	public static void ReadBreak(System.IO.BinaryReader r, int from)
	{
		byte owner = r.ReadByte(); int id = r.ReadInt32(); short idx = r.ReadInt16();
		if (Net.Server) { var p = Net.Packet(Msg.WebBreak); p.Write(owner); p.Write(id); p.Write(idx); p.Send(-1, from); return; }
		foreach (var w in webs)
			if (w.Owner == owner && w.Id == id && idx >= 0 && idx < w.Segs.Count && !w.Segs[idx].Broken) Break(w.Segs[idx], true);
	}

	static void Build(int owner, int id, Vector2 center, int level, int damage, DamageClass cls, int seed)
	{
		var w = new Web { Owner = owner, Id = id, Center = center, Damage = damage, Cls = cls, Radius = StandLevels.WebRadiusTiles(level) * 16f };
		int rings = StandLevels.WebRings(level), spokes = StandLevels.WebSpokes(level);
		var rnd = new Random(seed);
		float rot0 = (float)(rnd.NextDouble() * MathHelper.TwoPi);
		var pts = new Vector2[rings + 1, spokes];
		for (int k = 1; k <= rings; k++)
			for (int s = 0; s < spokes; s++)
			{
				float a = rot0 + s * MathHelper.TwoPi / spokes + (float)(rnd.NextDouble() - 0.5) * 0.12f;
				float r = w.Radius * k / rings * (1f + (float)(rnd.NextDouble() - 0.5) * 0.12f);
				pts[k, s] = center + a.ToRotationVector2() * r;
			}
		void Add(Vector2 a, Vector2 b) => w.Segs.Add(new Seg { A = a, B = b, Dist = Math.Max(Vector2.Distance(a, center), Vector2.Distance(b, center)), Variant = rnd.Next(3), Phase = (float)rnd.NextDouble() });
		for (int s = 0; s < spokes; s++)
		{
			Add(center, pts[1, s]);
			for (int k = 1; k < rings; k++) Add(pts[k, s], pts[k + 1, s]);
		}
		for (int k = 1; k <= rings; k++)
			for (int s = 0; s < spokes; s++) Add(pts[k, s], pts[k, (s + 1) % spokes]);
		if (level >= 7)
			for (int k = 1; k < rings; k++)
				for (int s = 0; s < spokes; s += 2) Add(pts[k, s], pts[k + 1, (s + 1) % spokes]);
		if (level >= StandLevels.SkillMaxLevel)
		{
			for (int k = 1; k < rings; k++)
				for (int s = 1; s < spokes; s += 2) Add(pts[k, s], pts[k + 1, (s - 1 + spokes) % spokes]);
			int mid = Math.Max(1, (rings + 1) / 2);
			for (int s = 0; s < spokes; s++) Add(pts[mid, s], pts[mid, (s + 2) % spokes]);
		}
		webs.Add(w);
	}

	public override void OnWorldUnload() => webs.Clear();

	static bool Visible(Web w, Seg s) => s.Dist <= ExpandRadius(w);
	static float ExpandRadius(Web w) => w.Radius * 1.15f * Math.Min(1f, w.Age / (float)ExpandTicks);

	public override void PostUpdateEverything()
	{
		if (Main.gameMenu) return;
		int sounds = 0;
		for (int i = webs.Count - 1; i >= 0; i--)
		{
			Web w = webs[i];
			Player o = w.Owner >= 0 && w.Owner < Main.maxPlayers ? Main.player[w.Owner] : null;
			if (o == null || !o.active) { webs.RemoveAt(i); continue; }
			if (o.GetModPlayer<StandPlayer>().FrozenInTime) continue;
			w.Age++;
			if (w.Age > w.Life) { webs.RemoveAt(i); continue; }
			if (w.Owner != Main.myPlayer) continue;
			Lighting.AddLight(w.Center, 0.1f, 0.5f, 0.25f);
			for (int si = 0; si < w.Segs.Count; si++)
			{
				Seg s = w.Segs[si];
				if (s.Broken || !Visible(w, s)) continue;
				for (int n = 0; n < Main.maxNPCs; n++)
				{
					NPC npc = Main.npc[n];
					if (!npc.active || npc.friendly || npc.dontTakeDamage || !npc.CanBeChasedBy()) continue;
					float pt = 0f;
					if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, s.A, s.B, 8f, ref pt)) continue;
					int dir = npc.Center.X >= w.Center.X ? 1 : -1;
					bool crit = Main.rand.Next(100) < o.GetTotalCritChance(w.Cls);
					var mods = npc.GetIncomingStrikeModifiers(w.Cls, dir);
					mods.ArmorPenetration += StandLevels.ArmorPen(o.GetModPlayer<StandPlayer>().Level);
					DamageColor.Strike(o, npc, mods.ToHitInfo(w.Damage, crit, WebKnockback, true, o.luck));
					BreakAndSend(w, si, sounds++ < 2);
					break;
				}
				if (s.Broken || !o.hostile) continue;
				for (int j = 0; j < Main.maxPlayers; j++)
				{
					Player t = Main.player[j];
					if (j == w.Owner || !t.active || t.dead || !t.hostile || t.immune || (o.team != 0 && o.team == t.team)) continue;
					float pt = 0f;
					if (!Collision.CheckAABBvLineCollision(t.position, t.Size, s.A, s.B, 8f, ref pt)) continue;
					int dir = t.Center.X >= w.Center.X ? 1 : -1;
					var reason = Terraria.DataStructures.PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral(Loc.T("Messages.WebDeath", t.name, o.name)));
					t.Hurt(reason, w.Damage, dir, true, false, -1, true, StandLevels.ArmorPen(o.GetModPlayer<StandPlayer>().Level), 0f, WebKnockback);
					BreakAndSend(w, si, sounds++ < 2);
					break;
				}
			}
		}
	}

	static void BreakAndSend(Web w, int idx, bool sound)
	{
		Break(w.Segs[idx], sound);
		if (Net.MP) { var p = Net.Packet(Msg.WebBreak); p.Write((byte)w.Owner); p.Write(w.Id); p.Write((short)idx); p.Send(); }
	}

	static void Break(Seg s, bool sound)
	{
		s.Broken = true;
		if (Main.dedServ) return;
		float len = Vector2.Distance(s.A, s.B);
		int n = Math.Clamp((int)(len / 10f), 4, 18);
		for (int i = 0; i < n; i++)
		{
			Vector2 at = Vector2.Lerp(s.A, s.B, Main.rand.NextFloat());
			Dust d = Dust.NewDustPerfect(at, i % 2 == 0 ? DustID.GemEmerald : DustID.FireworksRGB, Main.rand.NextVector2Circular(3f, 3f), 0, new Color(80, 255, 150), Main.rand.NextFloat(0.8f, 1.2f)); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
		if (sound) SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.35f, Pitch = 0.3f, MaxInstances = 4 }, Vector2.Lerp(s.A, s.B, 0.5f));
	}

	static Texture2D[] strand;
	static Texture2D glint;

	public override void PostDrawTiles()
	{
		if (webs.Count == 0 || Main.dedServ) return;
		strand ??= new[] { Req("WebStrand1"), Req("WebStrand2"), Req("WebStrand3") };
		glint ??= Req("WebDiagonalAnimated");
		var sb = Main.spriteBatch;
		sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (var w in webs) DrawWeb(sb, w, false);
		sb.End();
		sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (var w in webs) DrawWeb(sb, w, true);
		sb.End();
	}

	static Texture2D Req(string n) => ModContent.Request<Texture2D>("TBARX/Assets/Stands/HierophantGreen/" + n, AssetRequestMode.ImmediateLoad).Value;

	static void DrawWeb(SpriteBatch sb, Web w, bool additive)
	{
		float alpha = Math.Min(1f, (w.Life - w.Age) / (float)FadeTicks);
		float er = ExpandRadius(w);
		int glintFrame = (int)(Main.GlobalTimeWrappedHourly * 12f) % 7;
		foreach (var s in w.Segs)
		{
			if (s.Broken) continue;
			Vector2 a = s.A, b = s.B;
			float da = Vector2.Distance(a, w.Center), db = Vector2.Distance(b, w.Center);
			if (Math.Min(da, db) > er) continue;
			if (Math.Max(da, db) > er)
			{
				if (Math.Abs(da - db) < 4f) continue;
				Vector2 near = da < db ? a : b, far = da < db ? b : a;
				float t = (er - Math.Min(da, db)) / Math.Abs(da - db);
				a = near; b = Vector2.Lerp(near, far, MathHelper.Clamp(t, 0f, 1f));
			}
			Vector2 d = b - a;
			float len = d.Length();
			if (len < 2f) continue;
			float ang = d.ToRotation();
			if (!additive)
			{
				Texture2D t = strand[s.Variant];
				float rot = ang - MathHelper.PiOver2;
				Vector2 step = d / len;
				for (float done = 0f; done < len; done += 100f)
				{
					int h = (int)Math.Min(100f, len - done);
					sb.Draw(t, a + step * done - Main.screenPosition, new Rectangle(0, 0, t.Width, h), Color.White * (0.9f * alpha), rot, new Vector2(t.Width / 2f, 0f), 1f, SpriteEffects.None, 0f);
				}
			}
			else if (len > 30f)
			{
				float p = (Main.GlobalTimeWrappedHourly * 0.7f + s.Phase) % 1f;
				Vector2 at = Vector2.Lerp(a, b, p);
				Rectangle src = new(0, glintFrame * 50, 50, 50);
				sb.Draw(glint, at - Main.screenPosition, src, new Color(90, 255, 160) * (0.55f * alpha), ang + MathHelper.PiOver4, new Vector2(25f, 25f), 0.7f, SpriteEffects.None, 0f);
			}
		}
	}
}
