using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.ID;
using TBARX.Content;

namespace TBARX.Common;

public class StandArchive : ModSystem
{
	public static bool Open;
	static StandId selected = StandId.StarPlatinum;
	static int tab;
	static int progTier = -1;
	static Rectangle panelRect;

	const int PW = 820, PH = 500;
	static readonly Color Gold = new(235, 200, 95), GoldDark = new(120, 90, 30), Purple = new(70, 30, 95), Ink = new(225, 220, 235);

	internal static readonly StandId[] All = { StandId.StarPlatinum, StandId.TheWorld, StandId.KingCrimson, StandId.HierophantGreen, StandId.SilverChariot, StandId.MagiciansRed };

	internal static StandKit KitOf(StandId id) => id switch
	{
		StandId.StarPlatinum => StarPlatinumStand.Data,
		StandId.TheWorld => TheWorldStand.Data,
		StandId.KingCrimson => KingCrimsonStand.Data,
		StandId.HierophantGreen => HierophantGreenStand.Data,
		StandId.SilverChariot => SilverChariotStand.Data,
		StandId.MagiciansRed => MagiciansRedStand.Data,
		_ => null
	};

	internal static string Params(StandId id) => id switch
	{
		StandId.StarPlatinum => "AACAAA",
		StandId.TheWorld => "AACABB",
		StandId.KingCrimson => "AAE???",
		StandId.HierophantGreen => "CBABCD",
		StandId.SilverChariot => "CACBBC",
		StandId.MagiciansRed => "BBCBCD",
		_ => "??????"
	};

	static bool Known(StandPlayer sp, StandId id) => sp.Stand == id || sp.Discovered.Contains(id);

	public static void Toggle()
	{
		Open = !Open;
		if (!Open) return;
		var sp = Main.LocalPlayer.GetModPlayer<StandPlayer>();
		if (sp.Stand != StandId.None) selected = sp.Stand;
		progTier = -1;
		selScroll = Math.Max(0, Array.IndexOf(All, selected) - 1);
		Main.playerInventory = false;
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
		layers.Insert(i, new LegacyGameInterfaceLayer("TBARX: Stand Archive", () => { if (Open) Draw(Main.spriteBatch); return true; }, InterfaceScaleType.UI));
	}

	internal static Texture2D Tex(string path) => ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad).Value;
	static DynamicSpriteFont Font => FontAssets.MouseText.Value;
	static Texture2D Px => TextureAssets.MagicPixel.Value;

	static bool clickUsed;
	static bool Clicked(Rectangle r)
	{
		if (clickUsed || !r.Contains(Main.MouseScreen.ToPoint()) || !Main.mouseLeft || !Main.mouseLeftRelease) return false;
		if (clip.HasValue && !clip.Value.Contains(Main.MouseScreen.ToPoint())) return false;
		clickUsed = true;
		Main.mouseLeftRelease = false;
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
		return true;
	}

	static void Box(SpriteBatch sb, Rectangle r, Color fill, Color border, int t = 2) => UiBox(sb, r, fill, border, t);

	public static void UiBox(SpriteBatch sb, Rectangle r, Color fill, Color border, int t = 2)
	{
		float s = Main.UIScale;
		float Snap(float v) => (float)Math.Round(v * s) / s;
		float tp = Math.Max(1, (int)Math.Round(t * s)) / s;
		float ox0 = Snap(r.X - t), oy0 = Snap(r.Y - t), ox1 = Snap(r.Right + t), oy1 = Snap(r.Bottom + t);
		Fill(sb, ox0, oy0, ox1, oy1, border);
		Fill(sb, ox0 + tp, oy0 + tp, ox1 - tp, oy1 - tp, fill);
	}

	static void Line(SpriteBatch sb, float x, float y, float w, float h, Color c)
	{
		float s = Main.UIScale;
		float x0 = (float)Math.Round(x * s) / s, y0 = (float)Math.Round(y * s) / s;
		float ww = Math.Max(1, (int)Math.Round(w * s)) / s, hh = Math.Max(1, (int)Math.Round(h * s)) / s;
		Fill(sb, x0, y0, x0 + ww, y0 + hh, c);
	}

	static void Fill(SpriteBatch sb, float x0, float y0, float x1, float y1, Color c)
	{
		if (x1 <= x0 || y1 <= y0) return;
		sb.Draw(Px, new Vector2(x0, y0), new Rectangle(0, 0, 1, 1), c, 0f, Vector2.Zero, new Vector2(x1 - x0, y1 - y0), SpriteEffects.None, 0f);
	}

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
		Texture2D bg = Tex("TBARX/Assets/UI/ArchiveBackground");
		int srcW = (int)(bg.Height * (PW / (float)PH));
		float drift = (float)(Main.GlobalTimeWrappedHourly * 6f % Math.Max(1, bg.Width - srcW));
		sb.Draw(bg, panelRect, new Rectangle((int)drift, 0, Math.Min(bg.Width, srcW), bg.Height), Color.White);
		sb.Draw(Px, panelRect, Color.Black * 0.35f);

		Utils.DrawBorderString(sb, Loc.T("Archive.Title"), new Vector2(x + PW / 2f, y + 10), Gold, 1.05f, 0.5f, 0f);
		Utils.DrawBorderString(sb, Loc.T("Archive.Subtitle"), new Vector2(x + PW / 2f, y + 36), new Color(200, 170, 230), 0.72f, 0.5f, 0f);
		Rectangle close = new(x + PW - 34, y + 10, 24, 24);
		bool hc = close.Contains(Main.MouseScreen.ToPoint());
		Box(sb, close, hc ? new Color(140, 40, 60) : new Color(40, 20, 50), Gold, 1);
		Utils.DrawBorderString(sb, "X", new Vector2(close.Center.X, close.Center.Y + 2), Color.White, 0.85f, 0.5f, 0.5f);
		if (Clicked(close)) { Close(); return; }

		DrawLeft(sb, sp, x + 16, y + 60);
		DrawRight(sb, p, sp, x + 216, y + 60, PW - 232, PH - 76);
	}

	static void DrawLeft(SpriteBatch sb, StandPlayer sp, int x, int y)
	{
		bool owned = Known(sp, selected), current = sp.Stand == selected;
		var kit = KitOf(selected);
		int cx = x + 22;
		Texture2D card = Tex(current ? "TBARX/Assets/UI/StandCardCurrent" : "TBARX/Assets/UI/StandCard");
		sb.Draw(card, new Vector2(cx, y), Color.White);
		if (owned) DrawIdle(sb, kit, new Vector2(cx + 70, y + 72), 96f, 66f, Color.White);
		else sb.Draw(Tex("TBARX/Assets/UI/StandCardUnknown"), new Vector2(cx + 70, y + 72), null, Color.White, 0f, new Vector2(40, 40), 0.85f, SpriteEffects.None, 0f);
		string name = owned ? Loc.StandName(selected) : Loc.T("Archive.Locked");
		float ns = Math.Min(0.72f, 70f / Math.Max(1f, Font.MeasureString(name).X));
		Utils.DrawBorderString(sb, name, new Vector2(cx + 70, y + 175), Color.White, ns, 0.5f, 0.5f);

		int ty = y + 212, size = 40, gap = 4, colW = 184, arrowW = 18;
		bool scroll = All.Length * (size + gap) - gap > colW;
		int visible = scroll ? Math.Max(1, (colW - 2 * (arrowW + 4) + gap) / (size + gap)) : All.Length;
		int maxScroll = Math.Max(0, All.Length - visible);
		selScroll = Math.Clamp(selScroll, 0, maxScroll);
		int rowW = visible * (size + gap) - gap;
		int tx = x + (colW - rowW) / 2;
		if (scroll)
		{
			Rectangle row = new(x, ty, colW, size);
			if (row.Contains(Main.MouseScreen.ToPoint()))
			{
				Terraria.GameInput.PlayerInput.LockVanillaMouseScroll("TBARX/Archive");
				int wheel = Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI;
				if (wheel != 0) selScroll = Math.Clamp(selScroll - Math.Sign(wheel), 0, maxScroll);
			}
			Rectangle la = new(x + 2, ty + 6, arrowW, size - 12), ra = new(x + colW - arrowW - 2, ty + 6, arrowW, size - 12);
			ArrowButton(sb, la, "<", selScroll > 0, () => selScroll--);
			ArrowButton(sb, ra, ">", selScroll < maxScroll, () => selScroll++);
		}
		for (int v = 0; v < visible; v++)
		{
			int i = v + selScroll;
			if (i >= All.Length) break;
			StandId id = All[i];
			Rectangle r = new(tx + v * (size + gap), ty, size, size);
			bool sel = id == selected, hov = r.Contains(Main.MouseScreen.ToPoint());
			Box(sb, r, sel ? Purple * 0.95f : new Color(20, 12, 30) * 0.9f, sel ? Gold : hov ? new Color(200, 170, 230) : GoldDark, 2);
			if (Known(sp, id)) DrawIdle(sb, KitOf(id), r.Center.ToVector2(), size - 6f, size - 6f, Color.White);
			else sb.Draw(Tex("TBARX/Assets/UI/StandCardUnknown"), r.Center.ToVector2(), null, Color.White, 0f, new Vector2(40, 40), 0.45f, SpriteEffects.None, 0f);
			if (Clicked(r)) selected = id;
		}

		int ly = ty + size + 18;
		int lv = sp.Level, max = StandLevels.MaxLevel;
		Utils.DrawBorderString(sb, Loc.T("Archive.Level", lv, max), new Vector2(x + 92, ly), Gold, 0.85f, 0.5f, 0f);
		Rectangle bar = new(x + 12, ly + 26, 160, 10);
		Box(sb, bar, new Color(15, 10, 25), Color.Black, 1);
		sb.Draw(Px, new Rectangle(bar.X, bar.Y, (int)(bar.Width * (lv / (float)max)), bar.Height), Color.Lerp(GoldDark, Gold, 0.6f));
		if (max <= 20) for (int i = 1; i < max; i++) Line(sb, bar.X + bar.Width * i / max, bar.Y, 1, bar.Height, Color.Black * 0.6f);
		Utils.DrawBorderString(sb, StandLevels.Calamity ? Loc.T("Archive.ModeCalamity") : Loc.T("Archive.ModeVanilla"), new Vector2(x + 92, ly + 42), new Color(190, 180, 210), 0.65f, 0.5f, 0f);
	}

	static int selScroll;

	static void ArrowButton(SpriteBatch sb, Rectangle r, string label, bool enabled, Action onClick)
	{
		bool hov = enabled && r.Contains(Main.MouseScreen.ToPoint());
		Box(sb, r, hov ? Purple : new Color(20, 12, 30) * 0.9f, enabled ? (hov ? Gold : GoldDark) : Color.Black, 1);
		Utils.DrawBorderString(sb, label, new Vector2(r.Center.X, r.Center.Y + 2), enabled ? Gold : new Color(90, 80, 100), 0.8f, 0.5f, 0.5f);
		if (enabled && Clicked(r)) onClick();
	}

	static readonly Dictionary<string, Rectangle> contentBox = new();
	static Rectangle ContentBox(Texture2D t, int fh, string key)
	{
		if (contentBox.TryGetValue(key, out var r)) return r;
		var data = new Color[t.Width * fh];
		t.GetData(0, new Rectangle(0, 0, t.Width, fh), data, 0, data.Length);
		int x0 = t.Width, y0 = fh, x1 = -1, y1 = -1;
		for (int y = 0; y < fh; y++)
			for (int x = 0; x < t.Width; x++)
				if (data[y * t.Width + x].A > 10) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
		r = x1 < 0 ? new Rectangle(0, 0, t.Width, fh) : new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
		contentBox[key] = r;
		return r;
	}

	internal static void DrawIdle(SpriteBatch sb, StandKit kit, Vector2 center, float maxW, float maxH, Color c)
	{
		if (kit?.Idle == null) return;
		Texture2D t = Tex(kit.Idle.Path);
		int fh = t.Height / kit.Idle.Frames;
		Rectangle box = ContentBox(t, fh, kit.Idle.Path);
		float scale = Math.Min(1f, Math.Min(maxW / box.Width, maxH / box.Height));
		int frame = (int)(Main.GlobalTimeWrappedHourly * 60f / kit.Idle.Tpf) % kit.Idle.Frames;
		Vector2 origin = new(t.Width - (box.X + box.Width / 2f), box.Y + box.Height / 2f);
		sb.Draw(t, center, new Rectangle(0, frame * fh, t.Width, fh), c, 0f, origin, scale, SpriteEffects.FlipHorizontally, 0f);
	}

	static void DrawRight(SpriteBatch sb, Player p, StandPlayer sp, int x, int y, int w, int h)
	{
		string[] names = { Loc.T("Archive.Tabs.Profile"), Loc.T("Archive.Tabs.Skills"), Loc.T("Archive.Tabs.Progress") };
		int tw = 150;
		for (int i = 0; i < 3; i++)
		{
			Rectangle r = new(x + i * (tw + 6), y, tw, 28);
			bool sel = i == tab, hov = r.Contains(Main.MouseScreen.ToPoint());
			Box(sb, r, sel ? Purple : new Color(20, 12, 30) * 0.9f, sel ? Gold : hov ? new Color(200, 170, 230) : GoldDark, 2);
			Utils.DrawBorderString(sb, names[i], new Vector2(r.Center.X, r.Center.Y + 3), sel ? Gold : Ink, 0.78f, 0.5f, 0.5f);
			if (Clicked(r)) tab = i;
		}
		Rectangle body = new(x, y + 36, w, h - 36);
		Box(sb, body, new Color(12, 6, 20) * 0.78f, GoldDark, 2);
		int bx = body.X + 14, by = body.Y + 10, bw = body.Width - 28;
		bool owned = Known(sp, selected);
		if (tab == 2) { DrawProgress(sb, sp, bx, by, bw); return; }
		if (!owned) { DrawLocked(sb, sp, bx, by, bw); return; }
		int key = tab * 100 + (int)selected;
		if (key != scrollKey) { scrollKey = key; bodyScroll = 0f; contentH = 0f; }
		float viewH = body.Height - 18;
		float maxScroll = Math.Max(0f, contentH - viewH);
		if (maxScroll > 0f && body.Contains(Main.MouseScreen.ToPoint()))
		{
			Terraria.GameInput.PlayerInput.LockVanillaMouseScroll("TBARX/Archive");
			int wheel = Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI;
			if (wheel != 0) bodyScroll -= Math.Sign(wheel) * 36f;
		}
		bodyScroll = MathHelper.Clamp(bodyScroll, 0f, maxScroll);
		Rectangle view = new(body.X + 2, body.Y + 4, body.Width - 4, body.Height - 8);
		BeginClip(sb, view);
		int oy = by - (int)bodyScroll;
		int cw = maxScroll > 0f ? bw - 10 : bw;
		float end = tab == 0 ? DrawProfile(sb, p, sp, bx, oy, cw) : DrawSkills(sb, p, sp, bx, oy, cw);
		EndClip(sb);
		contentH = end - oy + 6f;
		if (maxScroll > 0f)
		{
			Rectangle track = new(body.Right - 9, body.Y + 6, 4, body.Height - 12);
			sb.Draw(Px, track, GoldDark * 0.6f);
			float frac = viewH / Math.Max(viewH, contentH);
			int th = Math.Max(18, (int)(track.Height * frac));
			int ty = track.Y + (int)((track.Height - th) * (bodyScroll / maxScroll));
			sb.Draw(Px, new Rectangle(track.X - 1, ty, 6, th), Gold);
		}
	}

	static int scrollKey = -1;
	static float bodyScroll, contentH;
	static Rectangle? clip;
	static Rectangle oldScissor;
	static RasterizerState oldRaster;

	static void BeginClip(SpriteBatch sb, Rectangle r)
	{
		clip = r;
		oldScissor = Main.graphics.GraphicsDevice.ScissorRectangle;
		oldRaster = Main.graphics.GraphicsDevice.RasterizerState;
		sb.End();
		float s = Main.UIScale;
		var vp = Main.graphics.GraphicsDevice.Viewport;
		Rectangle sc = new((int)(r.X * s), (int)(r.Y * s), (int)(r.Width * s), (int)(r.Height * s));
		sc = Rectangle.Intersect(sc, new Rectangle(0, 0, vp.Width, vp.Height));
		Main.graphics.GraphicsDevice.ScissorRectangle = sc;
		sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, ClipRaster, null, Main.UIScaleMatrix);
	}

	static void EndClip(SpriteBatch sb)
	{
		clip = null;
		sb.End();
		Main.graphics.GraphicsDevice.ScissorRectangle = oldScissor;
		sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, oldRaster ?? RasterizerState.CullCounterClockwise, null, Main.UIScaleMatrix);
	}

	static readonly RasterizerState ClipRaster = new() { CullMode = CullMode.None, ScissorTestEnable = true };

	static float Wrapped(SpriteBatch sb, string text, float x, float y, float w, float scale, Color c)
	{
		string[] lines = Utils.WordwrapString(text, Font, (int)(w / scale), 20, out int n);
		float lh = 22f * scale / 0.8f;
		for (int i = 0; i <= n && i < lines.Length; i++)
		{
			if (string.IsNullOrEmpty(lines[i])) continue;
			Utils.DrawBorderString(sb, lines[i].TrimEnd(), new Vector2(x, y), c, scale);
			y += lh;
		}
		return y;
	}

	static float Header(SpriteBatch sb, string text, float x, float y, float w)
	{
		Utils.DrawBorderString(sb, text, new Vector2(x, y), Gold, 0.85f);
		Line(sb, x, y + 22, w, 1, GoldDark);
		return y + 30;
	}

	static void DrawLocked(SpriteBatch sb, StandPlayer sp, int x, int y, int w)
	{
		float yy = Header(sb, Loc.T("Archive.LockedTitle"), x, y, w);
		yy = Wrapped(sb, Loc.T("Archive.LockedText"), x, yy, w, 0.8f, Ink);
		Texture2D unk = Tex("TBARX/Assets/UI/StandCardUnknown");
		sb.Draw(unk, new Vector2(x + w / 2f, yy + 90), null, Color.White * 0.8f, 0f, new Vector2(40, 40), 1.6f, SpriteEffects.None, 0f);
	}

	static float DrawProfile(SpriteBatch sb, Player p, StandPlayer sp, int x, int y, int w)
	{
		var kit = KitOf(selected);
		float yy = Wrapped(sb, Loc.T("Archive.Lore." + selected), x, y, w, 0.78f, new Color(210, 200, 225));
		yy += 8;
		yy = Header(sb, Loc.T("Archive.ParamTitle"), x, yy, w);
		string[] keys = { "Power", "Speed", "Range", "Durability", "Precision", "Potential" };
		string par = Params(selected);
		int cw = w / 3;
		for (int i = 0; i < 6; i++)
		{
			float cx = x + cw * (i % 3), cy = yy + 30 * (i / 3);
			Utils.DrawBorderString(sb, Loc.T("Archive.Param." + keys[i]), new Vector2(cx, cy + 4), Ink, 0.72f);
			Utils.DrawBorderString(sb, par[i].ToString(), new Vector2(cx + cw - 24, cy), RankColor(par[i]), 1.05f, 0.5f, 0f);
		}
		yy += 68;
		yy = Header(sb, Loc.T("Archive.StatsTitle"), x, yy, w);
		yy = DrawDamageType(sb, sp, x, yy, w);

		int lv = sp.Level;
		StatModifier sm = StandDamage.Total(p, sp.DmgClassFor(selected));
		int punch = (int)Math.Round(sm.ApplyTo(StandLevels.Dps(lv) * kit.DamageMult * kit.AccuracyComp * kit.AutoMult));
		int rush = (int)Math.Round(punch * kit.RushDpsMult);
		int range = (int)Math.Round(StandLevels.RangeTiles(lv, kit.MaxRangeTiles, kit.MinRangeTiles));
		int pen = StandLevels.ArmorPen(lv);
		if (kit.Magi)
		{
			int fb = (int)Math.Round(sm.ApplyTo(StandMinion.FireballBase(kit, lv)));
			yy = Wrapped(sb, Loc.T("Archive.FireballDps", punch, S(StandLevels.MagiBlastTiles(lv))), x, yy, w, 0.78f, Ink);
			yy = Wrapped(sb, Loc.T("Archive.FalconLine", (int)Math.Round(fb * kit.AutoMult * StandLevels.MagiFalconMult), S(StandLevels.MagiFalconBlastTiles(lv))), x, yy, w, 0.78f, Ink);
			yy = Wrapped(sb, Loc.T("Archive.RangeLine", range), x, yy, w, 0.78f, Ink);
			return Wrapped(sb, Loc.T("Archive.BurnLine", MagiBurn.DamageFor(p), StandLevels.MagiBurnTicks / 60), x, yy, w, 0.78f, Ink);
		}
		yy = Wrapped(sb, kit.Ranged ? Loc.T("Archive.ShotsDps", punch, pen) : Loc.T(kit.Chariot ? "Archive.ThrustDps" : "Archive.PunchDps", punch), x, yy, w, 0.78f, Ink);
		yy = Wrapped(sb, Loc.T("Archive.RushDps", rush, (int)(pen * kit.RushArmorPen)), x, yy, w, 0.78f, Ink);
		if (kit.Finisher != null)
		{
			int fin = (int)Math.Round(rush * kit.FinisherDpsMult);
			yy = Wrapped(sb, Loc.T("Archive.FinisherLine", fin, (int)(pen * kit.RushArmorPen)), x, yy, w, 0.78f, Ink);
		}
		yy = Wrapped(sb, Loc.T("Archive.RangeLine", range), x, yy, w, 0.78f, Ink);
		if (kit.Ranged) yy = Wrapped(sb, Loc.T("Archive.ShardsLine", StandLevels.ShardCount(lv)), x, yy, w, 0.78f, Ink);
		if (kit.DashFinisher) yy = Wrapped(sb, Loc.T("Archive.DashesLine", StandLevels.ChariotFinDashes(lv)), x, yy, w, 0.78f, Ink);
		if (kit.Id == StandId.KingCrimson)
			yy = Wrapped(sb, Loc.T("Archive.BleedLine", StandMinion.KcBleedFor(p), Loc.T("Archive.Dmg." + sp.DmgFor(StandId.KingCrimson)).ToLowerInvariant(), KcBleed.Duration / 60), x, yy, w, 0.78f, Ink);
		return yy;
	}

	internal static int DmgIcon(StandDmg d) => d switch { StandDmg.Summon => 4, StandDmg.Rogue => 5, StandDmg.Ranged => 2, StandDmg.Magic => 3, _ => 1 };

	static float DrawDamageType(SpriteBatch sb, StandPlayer sp, float x, float y, float w)
	{
		var opts = StandPlayer.DmgOptions(selected);
		StandDmg cur = sp.DmgFor(selected);
		bool canPick = sp.Stand == selected && opts.Length > 1;
		Utils.DrawBorderString(sb, Loc.T("Archive.DamageTitle"), new Vector2(x, y + 7), Ink, 0.75f);
		float lx = x + Font.MeasureString(Loc.T("Archive.DamageTitle")).X * 0.75f + 10f;
		Texture2D logo = Tex("TBARX/Assets/UI/DMGLogo");
		const int ih = 34;
		string hover = null;
		for (int i = 0; i < opts.Length; i++)
		{
			Rectangle r = new((int)lx + i * 36, (int)y, 30, 30);
			bool sel = opts[i] == cur, hov = r.Contains(Main.MouseScreen.ToPoint());
			Box(sb, r, sel ? Purple : new Color(20, 12, 30) * 0.9f, sel ? Gold : hov && canPick ? new Color(200, 170, 230) : GoldDark, sel ? 2 : 1);
			sb.Draw(logo, r.Center.ToVector2(), new Rectangle(0, ih * DmgIcon(opts[i]), 32, ih), sel ? Color.White : Color.White * 0.45f, 0f, new Vector2(16, 17), 0.75f, SpriteEffects.None, 0f);
			if (hov) hover = Loc.T("Archive.Dmg." + opts[i]);
			if (canPick && Clicked(r)) sp.DmgChoice[selected] = opts[i];
		}
		float tx = lx + opts.Length * 36 + 6;
		string name = Loc.T("Archive.Dmg." + cur);
		string note = canPick ? Loc.T("Archive.DamagePick") : opts.Length == 1 ? Loc.T("Archive.DamageFixed") : Loc.T("Archive.DamageOptions");
		Utils.DrawBorderString(sb, hover ?? name, new Vector2(tx, y + 1), new Color(255, 225, 140), 0.78f);
		Utils.DrawBorderString(sb, note, new Vector2(tx, y + 18), new Color(170, 160, 190), 0.62f);
		return y + 38;
	}

	internal static Color RankColor(char c) => c switch
	{
		'A' => new Color(255, 90, 110),
		'B' => new Color(255, 170, 80),
		'C' => new Color(255, 230, 100),
		'D' => new Color(140, 220, 120),
		'E' => new Color(120, 180, 255),
		_ => new Color(190, 170, 230)
	};

	static string V(object cur, object max) => cur.ToString();
	static string S(float seconds) => seconds.ToString("0.#");

	static float DrawSkills(SpriteBatch sb, Player p, StandPlayer sp, int x, int y, int w)
	{
		int lv = sp.Level, max = StandLevels.MaxLevel;
		StatModifier sm = StandDamage.Total(p, sp.DmgClassFor(selected));
		var kit = KitOf(selected);
		var (n1, n2) = Loc.SkillNames(selected);
		string id = selected.ToString();
		string cd180 = S(StandLevels.Cooldown(StandLevels.TimeStopCooldown(lv)));
		float yy = y;
		switch (selected)
		{
			case StandId.StarPlatinum:
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", V(StandLevels.BlockArmor(lv), StandLevels.BlockArmor(max)), V(S(StandLevels.BlockSeconds(lv)), S(StandLevels.BlockSeconds(max))), V(S(StandLevels.Cooldown(StandLevels.BlockCooldownFor(lv))), S(StandLevels.Cooldown(StandLevels.BlockCooldownFor(max)))),
						kit.BlockCounter != null ? (int)Math.Round(StandDamage.Total(Main.LocalPlayer, Main.LocalPlayer.GetModPlayer<StandPlayer>().DmgClassFor(StandId.StarPlatinum)).ApplyTo(StandMinion.FinisherHitFor(kit, lv, kit.BlockCounter[0]) * StandLevels.BlockCounterMult)) : 0));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", V(S(StandLevels.TimeStopSeconds(lv, kit.MaxTsSeconds)), S(kit.MaxTsSeconds)), cd180));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.StarPlatinum.Passive"),
					Loc.T($"Archive.Desc.{id}." + (StandLevels.Calamity ? "PassiveCalamity" : "Passive"), V((int)Math.Round(StandLevels.ToughDR(lv) * 100), (int)Math.Round(StandLevels.ToughDR(max) * 100))));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.StarPlatinum.Passive2"),
					Loc.T($"Archive.Desc.{id}.Passive2", (int)Math.Round(StandLevels.SpPrecisionCrit(lv))));
				break;
			case StandId.TheWorld:
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", V(S(StandLevels.Cooldown(StandLevels.TeleportCooldown(lv))), S(StandLevels.Cooldown(StandLevels.TeleportCooldown(max)))), (int)Math.Round(StandLevels.TeleportReachTiles(lv))));
				int knife = (int)Math.Round(sm.ApplyTo(StandLevels.PunchHit(lv, kit.DamageMult)));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", V(S(StandLevels.TimeStopSeconds(lv, kit.MaxTsSeconds)), S(kit.MaxTsSeconds)), cd180, knife, StandLevels.KnifeRings(lv) * StandLevels.KnivesPerRing, StandLevels.KnifeRings(lv), (int)(StandLevels.ArmorPen(lv) * kit.RushArmorPen)));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.TheWorld.Passive"),
					Loc.T($"Archive.Desc.{id}.Passive", (int)Math.Round(StandLevels.UndyingBloodPct(lv) * 100), StandLevels.UndyingBloodTicks / 60));
				break;
			case StandId.KingCrimson:
				int cut = (int)Math.Round(sm.ApplyTo(StandLevels.PunchHit(lv, kit.DamageMult) * StandLevels.CutDamageMult));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", cut, V(S(StandLevels.Cooldown(StandLevels.CutCooldown(lv))), S(StandLevels.Cooldown(StandLevels.CutCooldown(max)))), (int)Math.Round(StandLevels.TeleportReachTiles(lv))));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", V(S(StandLevels.TimeSkipSeconds(lv)), S(StandLevels.TimeSkipSeconds(max))), S(StandLevels.Cooldown(StandLevels.TimeSkipCooldown(lv)))));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.KingCrimson.Passive"),
					Loc.T($"Archive.Desc.{id}.Passive", V(S(StandLevels.Cooldown(StandLevels.EpitaphCooldown(lv))), S(StandLevels.Cooldown(StandLevels.EpitaphCooldown(max))))));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.KingCrimson.Passive2"),
					Loc.T($"Archive.Desc.{id}.Passive2", StandMinion.KcBleedFor(p), KcBleed.Duration / 60));
				break;
			case StandId.HierophantGreen:
			{
				int big = Math.Max(1, (int)Math.Round(sm.ApplyTo(StandMinion.ShardBase(kit, lv)))) * 5;
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", S(StandLevels.SharpSeconds(lv)), big, S(StandLevels.Cooldown(StandLevels.SharpCooldown(lv))), StandLevels.ArmorPen(lv), StandLevels.SharpMult(lv).ToString("0.#")));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", (int)Math.Round(StandLevels.WebRadiusTiles(lv)), StandLevels.WebSegments(lv), big, S(StandLevels.SplashSeconds), S(StandLevels.Cooldown(StandLevels.SplashCooldown(lv))), StandLevels.ArmorPen(lv)));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.HierophantGreen.Passive"),
					Loc.T($"Archive.Desc.{id}.Passive", (int)Math.Round(StandLevels.HgFlightTimeBoost(lv) * 100), (int)Math.Round(StandLevels.HgWingSpeedBoost(lv) * 100)));
				break;
			}
			case StandId.MagiciansRed:
			{
				float fbBase = sm.ApplyTo(StandMinion.FireballBase(kit, lv));
				int breath = (int)Math.Round(sm.ApplyTo(StandMinion.BreathBase(lv)));
				int cross = (int)Math.Round(fbBase * StandLevels.MagiCrossMult);
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", S(StandLevels.MagiFlameSeconds(lv)), breath, 60 / StandLevels.MagiBreathPeriod * StandLevels.MagiBreathCount(lv), S(StandLevels.Cooldown(StandLevels.SharpCooldown(lv)))));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", S(StandLevels.MagiCrossChargeTicks / 60f), cross, S(StandLevels.MagiCrossSeconds), S(StandLevels.Cooldown(StandLevels.MagiCrossCooldown(lv))), (int)Math.Round(StandLevels.RangeTiles(lv, kit.MaxRangeTiles, kit.MinRangeTiles) * 1.5f), (int)Math.Round(fbBase * StandLevels.MagiFieldMult)));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.MagiciansRed.Passive"),
					Loc.T($"Archive.Desc.{id}.Passive", MagiBurn.DamageFor(p), StandLevels.MagiBurnTicks / 60));
				break;
			}
			case StandId.SilverChariot:
			{
				float thrust = sm.ApplyTo(StandLevels.PunchHit(lv, kit.DamageMult));
				int parry = (int)Math.Round(thrust * StandLevels.ParryHitMult);
				int dash = (int)Math.Round(thrust * StandLevels.ChariotDashMult);
				int dist = (int)Math.Round(StandLevels.RangeTiles(lv, kit.MaxRangeTiles, kit.MinRangeTiles) * StandLevels.ChariotDashRangeMult);
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill1), Loc.T("Archive.Skill1Label"), n1,
					Loc.T($"Archive.Desc.{id}.Skill1", S(StandLevels.ParrySeconds), parry, parry * 3, S(StandLevels.Cooldown(StandLevels.ParryCooldown(lv)))));
				yy = Skill(sb, x, yy, w, Key(StandKeys.Skill2), Loc.T("Archive.Skill2Label"), n2,
					Loc.T($"Archive.Desc.{id}.Skill2", dist, dash, S(StandLevels.Cooldown(StandLevels.ChariotDashCooldown(lv))), (int)Math.Round(dash * StandLevels.ChariotShockMult)));
				yy = Skill(sb, x, yy, w, Loc.T("UI.PassiveKey"), Loc.T("Archive.PassiveLabel"), Loc.T("Skills.SilverChariot.Passive"),
					Loc.T($"Archive.Desc.{id}.Passive", (int)Math.Round(StandLevels.ChariotSpeed(lv) * 100), (int)Math.Round(StandLevels.ChariotAccel(lv) * 100)));
				break;
			}
		}
		return Wrapped(sb, Loc.T("Archive.KeysHint", Key(StandKeys.Summon), Key(StandKeys.Archive)), x, Math.Max(yy + 2, y + 300), w, 0.66f, new Color(170, 160, 190));
	}

	static string Key(ModKeybind k)
	{
		var keys = k?.GetAssignedKeys();
		return keys == null || keys.Count == 0 ? Loc.T("Archive.NoKey") : keys[0];
	}

	static float Skill(SpriteBatch sb, float x, float y, float w, string key, string label, string name, string desc)
	{
		float kw = Math.Max(22f, Font.MeasureString(key).X * 0.7f + 10f);
		Rectangle kr = new((int)x, (int)y, (int)kw, 22);
		Box(sb, kr, new Color(30, 18, 45), Gold, 1);
		Utils.DrawBorderString(sb, key, new Vector2(kr.Center.X, kr.Center.Y + 3), new Color(255, 220, 120), 0.7f, 0.5f, 0.5f);
		Utils.DrawBorderString(sb, name, new Vector2(x + kw + 8, y + 1), Color.White, 0.88f);
		Utils.DrawBorderString(sb, label, new Vector2(x + w, y + 4), new Color(190, 170, 230), 0.66f, 1f, 0f);
		float yy = Wrapped(sb, desc, x + 4, y + 26, w - 4, 0.72f, Ink);
		Line(sb, x, yy + 4, w, 1, GoldDark * 0.6f);
		return yy + 10;
	}

	static readonly Dictionary<int, Texture2D> headTex = new();

	static Texture2D BossHead(int type)
	{
		if (type <= 0) return null;
		if (headTex.TryGetValue(type, out var cached)) return cached;
		Texture2D tex = null;
		if (NPCLoader.GetNPC(type) is ModNPC m0 && ModContent.RequestIfExists<Texture2D>(m0.Texture + "_Head_Boss", out var a0, AssetRequestMode.ImmediateLoad))
		{
			headTex[type] = a0.Value;
			return a0.Value;
		}
		int idx = -1;
		try { if (ContentSamples.NpcsByNetId.TryGetValue(type, out NPC n)) idx = n.GetBossHeadTextureIndex(); } catch { }
		if (idx < 0 && type < NPCID.Sets.BossHeadTextures.Length) idx = NPCID.Sets.BossHeadTextures[type];
		if (idx >= 0 && idx < TextureAssets.NpcHeadBoss.Length && TextureAssets.NpcHeadBoss[idx] is { IsLoaded: true } a) tex = a.Value;
		if (tex == null && NPCLoader.GetNPC(type) is ModNPC m && ModContent.RequestIfExists<Texture2D>(m.Texture + "_Head_Boss", out var asset, AssetRequestMode.ImmediateLoad))
			tex = asset.Value;
		if (tex != null || !Main.gameMenu) headTex[type] = tex;
		return tex;
	}

	static void DrawIcon(SpriteBatch sb, CheckDef d, Rectangle r, bool done)
	{
		Color c = done ? Color.White : new Color(120, 110, 140);
		var heads = new List<Texture2D>();
		foreach (int t in d.Heads) { var h = BossHead(t); if (h != null) { heads.Add(h); if (!d.AllHeads) break; } }
		if (heads.Count > 0)
		{
			float step = heads.Count == 1 ? 0f : Math.Min(r.Width * 0.55f, r.Width * 1.6f / heads.Count);
			float start = r.Center.X - step * (heads.Count - 1) / 2f;
			for (int k = 0; k < heads.Count; k++)
			{
				var h = heads[k];
				float sc = Math.Min(1f, (r.Height + 2f) / Math.Max(h.Width, h.Height));
				sb.Draw(h, new Vector2(start + step * k, r.Center.Y), null, c, 0f, h.Size() / 2f, sc, SpriteEffects.None, 0f);
			}
			return;
		}
		if (d.Item > 0)
		{
			Main.instance.LoadItem(d.Item);
			Texture2D t = TextureAssets.Item[d.Item].Value;
			Rectangle src = Main.itemAnimations[d.Item] != null ? Main.itemAnimations[d.Item].GetFrame(t) : t.Frame();
			float sc = Math.Min(1f, (r.Height + 2f) / Math.Max(src.Width, src.Height));
			sb.Draw(t, r.Center.ToVector2(), src, c, 0f, src.Size() / 2f, sc, SpriteEffects.None, 0f);
		}
	}

	static void DrawProgress(SpriteBatch sb, StandPlayer sp, int x, int y, int w)
	{
		var list = Progression.List;
		bool[] checks = sp.Checks();
		if (list.Count == 0 || checks.Length != list.Count) return;
		int next = Array.IndexOf(checks, false);
		int doneAll = 0; foreach (bool b in checks) if (b) doneAll++;

		string head = sp.DevMode && CmdPerm.Allowed ? Loc.T("Archive.DevHint") : Loc.T("Archive.ProgressText");
		Utils.DrawBorderString(sb, head, new Vector2(x, y), sp.DevMode && CmdPerm.Allowed ? new Color(255, 160, 80) : new Color(210, 200, 225), Math.Min(0.68f, w / Math.Max(1f, Font.MeasureString(head).X)));
		float yy = y + 24;

		int tiers = 0; foreach (var d in list) tiers = Math.Max(tiers, d.Tier + 1);
		if (progTier < 0 || progTier >= tiers) progTier = next >= 0 ? list[next].Tier : tiers - 1;
		string[] tierKey = { "Pre", "Hardmode", "Post" };
		int tw = (w - 6 * (tiers - 1)) / tiers;
		for (int t = 0; t < tiers; t++)
		{
			int tot = 0, dn = 0;
			for (int i = 0; i < list.Count; i++) if (list[i].Tier == t) { tot++; if (checks[i]) dn++; }
			Rectangle r = new(x + t * (tw + 6), (int)yy, tw, 26);
			bool sel = t == progTier, hov = r.Contains(Main.MouseScreen.ToPoint());
			Box(sb, r, sel ? Purple : new Color(20, 12, 30) * 0.9f, sel ? Gold : hov ? new Color(200, 170, 230) : GoldDark, 1);
			string label = Loc.T("Archive.Tier." + tierKey[t]) + "  " + dn + "/" + tot;
			Color lc = dn == tot ? new Color(150, 230, 160) : sel ? Gold : Ink;
			Utils.DrawBorderString(sb, label, new Vector2(r.Center.X, r.Center.Y + 3), lc, Math.Min(0.72f, (tw - 10f) / Math.Max(1f, Font.MeasureString(label).X)), 0.5f, 0.5f);
			if (Clicked(r)) progTier = t;
		}
		yy += 34;

		var idx = new List<int>();
		for (int i = 0; i < list.Count; i++) if (list[i].Tier == progTier) idx.Add(i);
		bool two = idx.Count > 9;
		int colW = two ? (w - 10) / 2 : w;
		int perCol = two ? (idx.Count + 1) / 2 : idx.Count;
		float rowH = 23f;
		for (int k = 0; k < idx.Count; k++)
		{
			int i = idx[k];
			var d = list[i];
			bool done = checks[i];
			float cx = x + (colW + 10) * (k / perCol), cy = yy + rowH * (k % perCol);
			if (i == next) sb.Draw(Px, new Rectangle((int)cx - 2, (int)cy - 1, colW + 2, (int)rowH - 1), Gold * 0.14f);
			if (sp.DevMode && CmdPerm.Allowed)
			{
				Rectangle row = new((int)cx - 2, (int)cy - 1, colW + 2, (int)rowH - 1);
				bool forced = sp.DevOverride.ContainsKey(d.Tag);
				if (forced) sb.Draw(Px, row, new Color(255, 120, 40) * 0.16f);
				else if (row.Contains(Main.MouseScreen.ToPoint())) sb.Draw(Px, row, Color.White * 0.06f);
				if (Clicked(row)) sp.DevToggle(d.Tag, done);
			}
			Rectangle b = new((int)cx, (int)cy + 4, 13, 13);
			Box(sb, b, done ? new Color(60, 170, 90) : new Color(25, 15, 35), i == next ? Gold : Color.Black, 1);
			if (done)
			{
				sb.Draw(Px, new Vector2(b.X + 3, b.Y + 6), new Rectangle(0, 0, 1, 1), Color.White, MathHelper.PiOver4, Vector2.Zero, new Vector2(4f, 2f), SpriteEffects.None, 0f);
				sb.Draw(Px, new Vector2(b.X + 5, b.Y + 10), new Rectangle(0, 0, 1, 1), Color.White, -MathHelper.PiOver4 - 0.2f, Vector2.Zero, new Vector2(9f, 2f), SpriteEffects.None, 0f);
			}
			DrawIcon(sb, d, new Rectangle((int)cx + 18, (int)cy + 1, 20, 20), done);
			string label = (i + 1) + ". " + d.Name();
			float sc = Math.Min(0.7f, (colW - 46f) / Math.Max(1f, Font.MeasureString(label).X));
			Color c = done ? new Color(150, 230, 160) : i == next ? Gold : new Color(175, 165, 190);
			Utils.DrawBorderString(sb, label, new Vector2(cx + 44, cy + 3), c, sc);
		}
		yy += rowH * perCol + 8;
		Line(sb, x, yy, w, 1, GoldDark);
		yy += 6;
		string msg = next < 0 ? Loc.T("Archive.AllDone") : Loc.T("Archive.Next", list[next].Name());
		Utils.DrawBorderString(sb, msg, new Vector2(x, yy), Gold, Math.Min(0.78f, (w - 120f) / Math.Max(1f, Font.MeasureString(msg).X)));
		Utils.DrawBorderString(sb, Loc.T("Archive.Milestones", doneAll, list.Count), new Vector2(x + w, yy + 2), new Color(190, 180, 210), 0.68f, 1f, 0f);
	}
}
