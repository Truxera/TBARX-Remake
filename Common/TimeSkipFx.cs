using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;
using Terraria.UI;

namespace TBARX.Common;

public class TimeSkipFx : ModSystem
{
	static int startT = -1, endT = -1, cutT = -1;
	const int CutLen = 14;

	public static void CutFlash()
	{
		if (Main.dedServ) return;
		cutT = 0;
	}
	const int VfxFrames = 22, VfxTpf = 2;
	const int VfxTicks = VfxFrames * VfxTpf;
	const int StartTicks = VfxTicks + 12;

	public static void Begin()
	{
		if (Main.dedServ) return;
		startT = 0; endT = -1;
		Main.instance.CameraModifiers.Add(new PunchCameraModifier(Main.LocalPlayer.Center, Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2(), 7f, 9f, 22, 2000f, "TBARX_TimeSkip"));
	}

	public static void End()
	{
		if (Main.dedServ) return;
		startT = -1; endT = 0;
	}

	public override void PostUpdateEverything()
	{
		if (startT >= 0) startT++;
		if (endT >= 0 && ++endT > VfxTicks) endT = -1;
		if (cutT >= 0 && ++cutT > CutLen) cutT = -1;
	}

	public override void OnWorldUnload() { startT = endT = cutT = -1; }

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		layers.Insert(0, new LegacyGameInterfaceLayer("TBARX: Time Skip FX", () =>
		{
			try { Draw(Main.spriteBatch); } catch (Exception e) { Mod.Logger.Warn("Time skip FX: " + e.Message); }
			return true;
		}, InterfaceScaleType.None));
	}

	static Texture2D vignette;
	static BlendState multiply;

	static Texture2D MakeVignette(int n)
	{
		var tex = new Texture2D(Main.graphics.GraphicsDevice, n, n);
		var data = new Color[n * n];
		float c = (n - 1) / 2f;
		for (int y = 0; y < n; y++)
			for (int x = 0; x < n; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
				float a = MathHelper.Clamp((d - 0.45f) / 0.55f, 0f, 1f);
				a *= a;
				data[y * n + x] = new Color(a, a, a, a);
			}
		tex.SetData(data);
		return tex;
	}

	static void Draw(SpriteBatch sb)
	{
		Player p = Main.LocalPlayer;
		if (p == null || !p.active) return;
		bool skipping = p.GetModPlayer<StandPlayer>().Skipping && startT >= 0;
		if (!skipping && endT < 0 && cutT < 0) return;

		Texture2D px = TextureAssets.MagicPixel.Value;
		Rectangle full = new(0, 0, Main.screenWidth, Main.screenHeight);

		if (skipping)
		{
			float fade = Math.Min(1f, startT / 20f);
			multiply ??= new BlendState
			{
				ColorSourceBlend = Blend.DestinationColor, ColorDestinationBlend = Blend.Zero,
				AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One
			};
			sb.End();
			sb.Begin(SpriteSortMode.Deferred, multiply, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
			sb.Draw(px, full, Color.Lerp(Color.White, new Color(255, 150, 165), fade));
			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
			vignette ??= MakeVignette(128);
			sb.Draw(vignette, full, new Color(70, 0, 18) * (0.75f * fade));
			int seed = startT / 5;
			var rng = new Random(seed * 7919);
			for (int i = 0; i < 3; i++)
			{
				int y = rng.Next(Main.screenHeight), h = 2 + rng.Next(6);
				sb.Draw(px, new Rectangle(0, y, Main.screenWidth, h), new Color(255, 60, 110) * (0.07f * fade));
			}
		}

		bool starting = skipping && startT < StartTicks;
		int g = starting ? startT : (endT >= 0 && endT < VfxTicks ? endT : -1);
		if (g >= 0 && ModContent.RequestIfExists<Texture2D>("TBARX/Assets/Effects/TimeSkipVFX", out Asset<Texture2D> vfx, AssetRequestMode.ImmediateLoad))
		{
			Texture2D t = vfx.Value;
			int fh = t.Height / VfxFrames;
			int frame = Math.Min(VfxFrames - 1, starting ? g * VfxFrames / StartTicks : g / VfxTpf);
			sb.Draw(t, full, new Rectangle(0, frame * fh, t.Width, fh), Color.White);
		}

		if (cutT >= 0 && ModContent.RequestIfExists<Texture2D>("TBARX/Assets/Effects/TimeSkipVFX", out Asset<Texture2D> vfx2, AssetRequestMode.ImmediateLoad))
		{
			Texture2D t = vfx2.Value;
			int fh = t.Height / VfxFrames;
			int frame = Math.Min(VfxFrames - 1, 8 + cutT);
			sb.Draw(t, full, new Rectangle(0, frame * fh, t.Width, fh), Color.White * (1f - cutT / (float)CutLen));
			sb.Draw(px, full, new Color(190, 15, 50) * (0.3f * (1f - cutT / (float)CutLen)));
		}

		if (skipping && startT < 30) sb.Draw(px, full, new Color(200, 20, 55) * (0.4f * (1f - startT / 30f)));
		if (endT >= 0 && endT < 14) sb.Draw(px, full, Color.White * (0.3f * (1f - endT / 14f)));
	}
}
