using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace TBARX.Common;

public class StandWings : GlobalItem
{
	public override bool AppliesToEntity(Item item, bool lateInstantiation) => item.wingSlot > 0;

	static bool On(Player p) => p.GetModPlayer<StandPlayer>().HgFlightActive;

	public override void HorizontalWingSpeeds(Item item, Player player, ref float speed, ref float acceleration)
	{
		if (!On(player)) return;
		float m = 1f + StandLevels.HgWingSpeedBoost(player.GetModPlayer<StandPlayer>().Level);
		speed *= m; acceleration *= m;
	}

	public override void VerticalWingSpeeds(Item item, Player player, ref float ascentWhenFalling, ref float ascentWhenRising, ref float maxCanAscendMultiplier, ref float maxAscentMultiplier, ref float constantAscend)
	{
		if (!On(player)) return;
		float m = 1f + StandLevels.HgWingSpeedBoost(player.GetModPlayer<StandPlayer>().Level);
		ascentWhenFalling *= m; ascentWhenRising *= m; maxAscentMultiplier *= m; constantAscend *= m;
	}
}

public class HgThreadJump : ExtraJump
{
	public override Position GetDefaultPosition() => new After(BlizzardInABottle);
	public override float GetDurationMultiplier(Player player) => 1.2f;
	public override void UpdateHorizontalSpeeds(Player player) { }

	public override void OnStarted(Player player, ref bool playSound)
	{
		playSound = false;
		if (player.whoAmI == Main.myPlayer) Net.SendThreadJump(player.whoAmI);
		Play(player);
	}

	public static void Play(Player player)
	{
		if (Main.dedServ) return;
		SoundEngine.PlaySound(SoundID.Item101 with { Volume = 0.3f, Pitch = 0.45f }, player.Bottom);
		SoundEngine.PlaySound(SoundID.Item153 with { Volume = 0.25f, Pitch = 0.6f }, player.Bottom);
		HgThreadFx.Add(player.whoAmI, player.Bottom + new Vector2(0f, 4f));
		for (int i = 0; i < 12; i++)
		{
			Dust d = Dust.NewDustPerfect(player.Bottom + new Vector2(Main.rand.NextFloat(-14f, 14f), 2f), DustID.GemEmerald, new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(0.5f, 2.5f)), 80, default, 0.9f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}

	public override void ShowVisuals(Player player)
	{
		if (Main.rand.NextBool(2))
		{
			Dust d = Dust.NewDustPerfect(player.Bottom + new Vector2(Main.rand.NextFloat(-10f, 10f), 0f), DustID.FireworksRGB, new Vector2(0f, 1.5f), 0, new Color(80, 255, 150), 0.7f); TimeStopWorldFx.Mark(d);
			d.noGravity = true;
		}
	}
}

public class HgThreadFx : ModSystem
{
	sealed class Fx { public Vector2 Feet; public int Who, T; }
	static readonly System.Collections.Generic.List<Fx> list = new();
	const int Life = 34;

	public static void Add(int who, Vector2 feet) { if (!Main.dedServ && list.Count < 12) list.Add(new Fx { Who = who, Feet = feet }); }
	public override void PostUpdateEverything()
	{
		for (int i = list.Count - 1; i >= 0; i--)
		{
			var f = list[i];
			Player p = Main.player[f.Who];
			if (!Main.dedServ && p.active && f.T < 30 && Main.rand.NextBool(2))
			{
				Dust d = Dust.NewDustPerfect(p.Bottom + new Vector2(Main.rand.NextFloat(-10f, 10f), -2f), Main.rand.NextBool(3) ? DustID.GemEmerald : DustID.FireworksRGB, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.8f, 2f)), 60, new Color(80, 255, 150), Main.rand.NextFloat(0.6f, 0.95f)); TimeStopWorldFx.Mark(d);
				d.noGravity = true;
			}
			if (++f.T >= Life) list.RemoveAt(i);
		}
	}
	public override void OnWorldUnload() => list.Clear();

	static void Line(Microsoft.Xna.Framework.Graphics.SpriteBatch sb, Vector2 a, Vector2 b, Color c, float w)
	{
		Vector2 d = b - a; float len = d.Length(); if (len < 0.5f) return;
		sb.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1), c, d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, w), Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
	}

	static void Curve(Microsoft.Xna.Framework.Graphics.SpriteBatch sb, Vector2 a, Vector2 ctrl, Vector2 b, float upTo, Color glow, Color core)
	{
		const int n = 18;
		Vector2 prev = a;
		for (int i = 1; i <= n; i++)
		{
			float t = i / (float)n * upTo;
			Vector2 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * ctrl + t * t * b;
			Line(sb, prev, p, glow, 5f);
			Line(sb, prev, p, core, 2f);
			prev = p;
		}
	}

	public override void PostDrawTiles()
	{
		if (list.Count == 0) return;
		var sb = Main.spriteBatch;
		sb.Begin(Microsoft.Xna.Framework.Graphics.SpriteSortMode.Deferred, Microsoft.Xna.Framework.Graphics.BlendState.Additive, Microsoft.Xna.Framework.Graphics.SamplerState.LinearClamp, Microsoft.Xna.Framework.Graphics.DepthStencilState.None, Microsoft.Xna.Framework.Graphics.RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (var f in list)
		{
			float fade = f.T < Life - 12 ? 1f : (Life - f.T) / 12f;
			Color glow = new Color(40, 230, 120) * (0.5f * fade), core = new Color(200, 255, 220) * fade;
			float open = MathHelper.Clamp(f.T / 4f, 0f, 1f);
			Vector2 la = f.Feet + new Vector2(-58f * open, 14f * open), ra = f.Feet + new Vector2(58f * open, 14f * open);
			float k = f.T;
			float sag = 22f * (float)Math.Exp(-k / 7f) * (float)Math.Cos(k * 0.55f);
			Vector2 ctrl = f.Feet + new Vector2(0f, 14f + sag * 2f);
			Curve(sb, la, ctrl, ra, 1f, glow, core);
			Texture2D px = Terraria.GameContent.TextureAssets.MagicPixel.Value;
			foreach (var an in new[] { la, ra })
			{
				float s = 5f + 3f * (float)Math.Sin(f.T * 0.6f);
				sb.Draw(px, an - Main.screenPosition, new Rectangle(0, 0, 1, 1), core, 0.785f, new Vector2(0.5f, 0.5f), new Vector2(s, 2f), Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
				sb.Draw(px, an - Main.screenPosition, new Rectangle(0, 0, 1, 1), core, -0.785f, new Vector2(0.5f, 0.5f), new Vector2(s, 2f), Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
			}
		}
		sb.End();
	}
}

public class HgThreadJumpPlayer : ModPlayer
{
	public override void PostUpdateEquips()
	{
		if (Player.GetModPlayer<StandPlayer>().HgFlightActive && Player.wingTimeMax <= 0)
			Player.GetJumpState<HgThreadJump>().Enable();
	}
}
