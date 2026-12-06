using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using TBARX.Content;
using TBARX.Items;

namespace TBARX.Common;

public class ArrowSelect : ModSystem
{
	public static bool Open;
	static StandId pick = StandId.None;
	static Rectangle panelRect;
	const int PH = 430;
	static int PW => Math.Max(760, StandArchive.All.Length * 140 + (StandArchive.All.Length - 1) * 30 + 40);
	static readonly Color Gold = new(235, 200, 95), GoldDark = new(120, 90, 30), Purple = new(70, 30, 95), Ink = new(225, 220, 235);

	public static void OpenScreen()
	{
		Open = true; pick = StandId.None;
		Main.playerInventory = false;
		StandArchive.Open = false;
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuOpen);
	}

	static void Close()
	{
		if (!Open) return;
		Open = false;
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuClose);
	}

	public override void OnWorldUnload() { Open = false; }

	public override void UpdateUI(GameTime gameTime)
	{
		if (!Open) return;
		if (Main.gameMenu || Main.playerInventory || Main.ingameOptionsWindow || Main.LocalPlayer.dead) { Close(); return; }
		if (panelRect.Contains(Main.MouseScreen.ToPoint())) Main.LocalPlayer.mouseInterface = true;
	}

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
		if (i < 0) i = layers.Count;
		layers.Insert(i, new LegacyGameInterfaceLayer("TBARX: Stand Arrow", () => { if (Open) Draw(Main.spriteBatch); return true; }, InterfaceScaleType.UI));
	}

	static bool clickUsed;
	static bool Clicked(Rectangle r)
	{
		if (clickUsed || !r.Contains(Main.MouseScreen.ToPoint()) || !Main.mouseLeft || !Main.mouseLeftRelease) return false;
		clickUsed = true; Main.mouseLeftRelease = false;
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
		return true;
	}

	static Texture2D Px => TextureAssets.MagicPixel.Value;
	static void Box(SpriteBatch sb, Rectangle r, Color fill, Color border, int t = 2) => StandArchive.UiBox(sb, r, fill, border, t);

	static void Draw(SpriteBatch sb)
	{
		clickUsed = false;
		Player p = Main.LocalPlayer;
		var sp = p.GetModPlayer<StandPlayer>();
		var vpSize = Main.graphics.GraphicsDevice.Viewport;
		float uiW = vpSize.Width / Main.UIScale, uiH = vpSize.Height / Main.UIScale;
		int x = (int)Math.Max(8, (uiW - PW) / 2f), y = (int)Math.Max(8, (uiH - PH) / 2f);
		panelRect = new Rectangle(x, y, PW, PH);
		if (panelRect.Contains(Main.MouseScreen.ToPoint())) p.mouseInterface = true;

		sb.Draw(Px, new Rectangle(x - 4, y - 4, PW + 8, PH + 8), Color.Black * 0.85f);
		sb.Draw(Px, new Rectangle(x - 2, y - 2, PW + 4, PH + 4), Gold);
		Texture2D bg = StandArchive.Tex("TBARX/Assets/UI/ArchiveBackground");
		int srcW = (int)(bg.Height * (PW / (float)PH));
		float drift = (float)(Main.GlobalTimeWrappedHourly * 6f % Math.Max(1, bg.Width - srcW));
		sb.Draw(bg, panelRect, new Rectangle((int)drift, 0, Math.Min(bg.Width, srcW), bg.Height), Color.White);
		sb.Draw(Px, panelRect, Color.Black * 0.35f);

		Utils.DrawBorderString(sb, Loc.T("Arrow.Title"), new Vector2(x + PW / 2f, y + 12), Gold, 1.05f, 0.5f, 0f);
		Utils.DrawBorderString(sb, Loc.T("Arrow.Subtitle"), new Vector2(x + PW / 2f, y + 38), new Color(200, 170, 230), 0.72f, 0.5f, 0f);
		Rectangle close = new(x + PW - 34, y + 10, 24, 24);
		Box(sb, close, close.Contains(Main.MouseScreen.ToPoint()) ? new Color(140, 40, 60) : new Color(40, 20, 50), Gold, 1);
		Utils.DrawBorderString(sb, "X", new Vector2(close.Center.X, close.Center.Y + 2), Color.White, 0.85f, 0.5f, 0.5f);
		if (Clicked(close)) { Close(); return; }

		var all = StandArchive.All;
		int cw = 140, ch = 200, gap = 30;
		int rowW = all.Length * cw + (all.Length - 1) * gap;
		int cx0 = x + (PW - rowW) / 2, cy = y + 70;
		for (int i = 0; i < all.Length; i++)
		{
			StandId id = all[i];
			var kit = StandArchive.KitOf(id);
			Rectangle r = new(cx0 + i * (cw + gap), cy, cw, ch);
			bool current = sp.Stand == id, sel = pick == id, hov = r.Contains(Main.MouseScreen.ToPoint()) && !current;
			float pulse = 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f);
			if (sel || hov)
			{
				Color glow = kit.AuraColor * (sel ? 0.55f + 0.25f * pulse : 0.35f); glow.A = 0;
				for (int k = 1; k <= 4; k++) sb.Draw(Px, new Rectangle(r.X - k * 2, r.Y - k * 2, r.Width + k * 4, r.Height + k * 4), glow * (0.5f / k));
			}
			Texture2D card = StandArchive.Tex(sel ? "TBARX/Assets/UI/StandCardCurrent" : "TBARX/Assets/UI/StandCard");
			sb.Draw(card, new Vector2(r.X, r.Y), current ? Color.Gray * 0.7f : Color.White);
			StandArchive.DrawIdle(sb, kit, new Vector2(r.X + 70, r.Y + 72), 96f, 66f, current ? Color.Gray : Color.White);
			string name = StandPlayer.StandName(id);
			float ns = Math.Min(0.72f, 70f / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(name).X));
			Utils.DrawBorderString(sb, name, new Vector2(r.X + 70, r.Y + 175), Color.White, ns, 0.5f, 0.5f);
			string kind = current ? Loc.T("Arrow.Current") : Loc.T(kit.Ranged ? "Arrow.RangedKind" : "Arrow.MeleeKind");
			Utils.DrawBorderString(sb, kind, new Vector2(r.Center.X, r.Bottom + 8), current ? new Color(170, 160, 185) : kit.AuraColor, 0.7f, 0.5f, 0f);
			string par = StandArchive.Params(id);
			for (int k = 0; k < 6; k++)
				Utils.DrawBorderString(sb, par[k].ToString(), new Vector2(r.X + 18 + k * 21, r.Bottom + 30), StandArchive.RankColor(par[k]), 0.75f, 0.5f, 0f);
			var opts = StandPlayer.DmgOptions(id);
			Texture2D logo = StandArchive.Tex("TBARX/Assets/UI/DMGLogo");
			int iw = 24, ig = 4, ix0 = r.Center.X - (opts.Length * iw + (opts.Length - 1) * ig) / 2;
			var names = new List<string>();
			for (int k = 0; k < opts.Length; k++)
			{
				Rectangle ir = new(ix0 + k * (iw + ig), r.Bottom + 52, iw, iw);
				Box(sb, ir, new Color(20, 12, 30) * 0.9f, GoldDark, 1);
				sb.Draw(logo, ir.Center.ToVector2(), new Rectangle(0, 34 * StandArchive.DmgIcon(opts[k]), 32, 34), Color.White, 0f, new Vector2(16, 17), 0.62f, SpriteEffects.None, 0f);
				names.Add(Loc.T("Archive.Dmg." + opts[k]));
			}
			string dn = string.Join(" / ", names);
			float ds = Math.Min(0.6f, (cw + 20f) / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(dn).X));
			Utils.DrawBorderString(sb, dn, new Vector2(r.Center.X, r.Bottom + 82), new Color(255, 225, 140), ds, 0.5f, 0f);
			if (!current && Clicked(r)) pick = id;
		}

		bool can = pick != StandId.None && pick != sp.Stand;
		Rectangle ok = new(x + PW / 2 - 110, y + PH - 52, 220, 34);
		bool hovOk = can && ok.Contains(Main.MouseScreen.ToPoint());
		Color tint = can ? StandArchive.KitOf(pick).AuraColor : GoldDark;
		Box(sb, ok, hovOk ? Purple : new Color(25, 14, 35), can ? tint : Color.Black, 2);
		string label = can ? Loc.T("Arrow.Awaken", StandPlayer.StandName(pick)) : Loc.T("Arrow.Choose");
		Utils.DrawBorderString(sb, label, new Vector2(ok.Center.X, ok.Center.Y + 3), can ? Gold : new Color(150, 140, 160), Math.Min(0.82f, 200f / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(label).X)), 0.5f, 0.5f);
		if (can && Clicked(ok)) Confirm(p, sp);
	}

	static void Confirm(Player p, StandPlayer sp)
	{
		if (!p.ConsumeItem(ModContent.ItemType<StandArrow>())) { Close(); return; }
		StandId id = pick;
		sp.ReceiveStand(id, null);
		Main.NewText(Loc.T("Messages.StandAwakened", StandPlayer.StandName(id)), 255, 255, 255);
		Open = false;
	}
}
