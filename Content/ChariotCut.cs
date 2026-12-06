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

public class ChariotCut : GlobalNPC
{
	public override bool InstancePerEntity => true;
	int pin, pinTotal, burst;
	bool hold;
	byte style;
	public bool Impaled => pin > 0 && style == 1;
	Vector2 pinPos;
	float seed;
	const int BurstTicks = 16;
	static readonly Color Silver = new(185, 205, 255);

	static readonly HashSet<int> bossParts = new() {
		NPCID.SkeletronHand, NPCID.PrimeCannon, NPCID.PrimeSaw, NPCID.PrimeVice, NPCID.PrimeLaser,
		NPCID.GolemFistLeft, NPCID.GolemFistRight, NPCID.GolemHead, NPCID.GolemHeadFree,
		NPCID.MoonLordHand, NPCID.MoonLordHead, NPCID.MoonLordCore, NPCID.MoonLordFreeEye, NPCID.WallofFleshEye,
		NPCID.MartianSaucerCannon, NPCID.MartianSaucerTurret, NPCID.MartianSaucerCore };

	public static bool BossLike(NPC n)
	{
		if (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || bossParts.Contains(n.type)) return true;
		if (n.realLife >= 0 && n.realLife < Main.maxNPCs && n.realLife != n.whoAmI)
		{
			NPC head = Main.npc[n.realLife];
			if (head.active && (head.boss || NPCID.Sets.ShouldBeCountedAsBoss[head.type])) return true;
		}
		return false;
	}

	public static void PinAll(List<int> ids, int ticks, byte style = 0) { foreach (int i in ids) Pin(i, ticks, style); }

	public static void Pin(int idx, int ticks, byte style = 0)
	{
		if (idx < 0 || idx >= Main.maxNPCs) return;
		NPC n = Main.npc[idx];
		if (!n.active) return;
		var g = n.GetGlobalNPC<ChariotCut>();
		g.pin = g.pinTotal = ticks + 2;
		g.pinPos = n.position; g.burst = 0;
		g.hold = !BossLike(n);
		g.seed = Main.rand.NextFloat(MathHelper.TwoPi);
		g.style = style;
	}

	public static void Release(NPC n)
	{
		if (n == null || !n.active) return;
		var g = n.GetGlobalNPC<ChariotCut>();
		if (g.pin <= 0) return;
		g.pin = 0;
		g.Burst(n);
	}

	public override void PostAI(NPC npc)
	{
		if (pin > 0)
		{
			if (hold) { npc.position = pinPos; npc.velocity = Vector2.Zero; }
			if (style == 1 && !Main.dedServ && pin % 4 == 0)
			{
				Dust d = Dust.NewDustPerfect(npc.Center + Main.rand.NextVector2Circular(npc.width * 0.3f, npc.height * 0.3f), DustID.Blood, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.5f, 2f)), 0, default, 1.2f); TimeStopWorldFx.Mark(d);
			}
			if (--pin == 0) Burst(npc);
		}
		if (burst > 0) burst--;
	}

	void Burst(NPC npc)
	{
		burst = BurstTicks;
		if (Main.dedServ) return;
		if (style == 1)
		{
			for (int i = 0; i < 18; i++)
			{
				Dust d = Dust.NewDustPerfect(npc.Center, DustID.Blood, Main.rand.NextVector2Circular(5f, 5f), 0, default, 1.5f); TimeStopWorldFx.Mark(d);
			}
			return;
		}
		SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.55f, Pitch = 0.35f, MaxInstances = 4 }, npc.Center);
		float len = CutLength(npc);
		for (int k = 0; k < 3; k++)
		{
			float a = CutAngle(k);
			Vector2 dir = a.ToRotationVector2();
			for (int i = 0; i < 12; i++)
			{
				float t = Main.rand.NextFloat(-0.5f, 0.5f);
				Vector2 at = npc.Center + CutOffset(k) + dir * (t * len);
				Vector2 v = dir.RotatedBy(MathHelper.PiOver2 * (Main.rand.NextBool() ? 1 : -1)) * Main.rand.NextFloat(1f, 4f) + dir * Main.rand.NextFloat(-2f, 2f);
				Dust d = Dust.NewDustPerfect(at, DustID.FireworksRGB, v, 0, Color.Lerp(Silver, Color.White, Main.rand.NextFloat(0.7f)), Main.rand.NextFloat(0.8f, 1.3f)); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
		}
	}

	void DrawImpaled(NPC npc, SpriteBatch sb, Vector2 screenPos)
	{
		if (pin <= 0) return;
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		Rectangle one = new(0, 0, 1, 1);
		float t = Main.GlobalTimeWrappedHourly;
		float r = Math.Max(npc.width, npc.height) * 0.5f + 10f + 3f * (float)Math.Sin(t * 14f);
		Vector2 c = npc.Center - screenPos;
		Color col = new Color(235, 30, 70) * 0.55f; col.A = 0;
		const int seg = 36;
		for (int i = 0; i < seg; i++)
		{
			if (i % 3 == 2) continue;
			float a = t * 2f + i * MathHelper.TwoPi / seg;
			sb.Draw(px, c + a.ToRotationVector2() * r, one, col, a + MathHelper.PiOver2, new Vector2(0f, 0.5f), new Vector2(MathHelper.TwoPi * r / seg + 1f, 2f), SpriteEffects.None, 0f);
		}
	}

	float CutAngle(int k) => seed + k * 1.05f + (k % 2 == 0 ? 0f : 0.25f);
	Vector2 CutOffset(int k) => new Vector2((k - 1) * 6f, (k - 1) * 4f).RotatedBy(seed);
	static float CutLength(NPC n) => Math.Min(260f, Math.Max(n.width, n.height) * 1.25f + 34f);

	public override void PostDraw(NPC npc, SpriteBatch sb, Vector2 screenPos, Color drawColor)
	{
		if (pin <= 0 && burst <= 0) return;
		if (style == 1) { DrawImpaled(npc, sb, screenPos); return; }
		Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
		Rectangle one = new(0, 0, 1, 1);
		float len = CutLength(npc);
		for (int k = 0; k < 3; k++)
		{
			float a = CutAngle(k);
			Vector2 dir = a.ToRotationVector2(), nrm = dir.RotatedBy(MathHelper.PiOver2);
			Vector2 c = npc.Center + CutOffset(k) - screenPos;
			Vector2 start = c - dir * (len * 0.5f);
			if (pin > 0)
			{
				int age = pinTotal - pin;
				float grow = MathHelper.Clamp((age - k * 3) / 4f, 0f, 1f);
				if (grow <= 0f) continue;
				float shimmer = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 30f + k * 2.1f);
				sb.Draw(px, start, one, Color.White * shimmer, a, new Vector2(0f, 0.5f), new Vector2(len * grow, 2f), SpriteEffects.None, 0f);
				if (grow < 1f)
				{
					Vector2 tip = start + dir * (len * grow);
					sb.Draw(px, tip, one, Color.White, MathHelper.PiOver4, new Vector2(0.5f), new Vector2(4f, 4f), SpriteEffects.None, 0f);
				}
			}
			else
			{
				float b = burst / (float)BurstTicks;
				float open = 1f - b;
				float L = len * (1f + 0.25f * open);
				Vector2 st = c - dir * (L * 0.5f);
				float gap = 1f + 7f * (float)Math.Sqrt(open);
				float thick = MathHelper.Lerp(2f, 1f, open);
				for (int s2 = -1; s2 <= 1; s2 += 2)
					sb.Draw(px, st + nrm * (s2 * gap), one, Color.White * b, a, new Vector2(0f, 0.5f), new Vector2(L, thick), SpriteEffects.None, 0f);
			}
		}
	}
}
