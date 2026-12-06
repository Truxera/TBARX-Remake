using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ModLoader;

namespace TBARX.Common;

public class TimeStopWorldFx : ModSystem
{
	static bool On => TimeStopSystem.Frozen && !Main.gameMenu;

	public static readonly object StandDustTag = new();
	public static void Mark(Dust d) { if (d != null && d.customData == null) d.customData = StandDustTag; }

	public override void Load()
	{
		if (Main.dedServ) return;
		On_Rain.Update += RainUpdate;
		On_Rain.MakeRain += MakeRain;
		On_Cloud.UpdateClouds += UpdateClouds;
		On_Gore.Update += GoreUpdate;
		On_Main.AnimateTiles += AnimateTiles;
		On_TileDrawing.Update += TileDrawingUpdate;
		On_Dust.UpdateDust += UpdateDust;
	}

	public override void Unload()
	{
		On_Rain.Update -= RainUpdate;
		On_Rain.MakeRain -= MakeRain;
		On_Cloud.UpdateClouds -= UpdateClouds;
		On_Gore.Update -= GoreUpdate;
		On_Main.AnimateTiles -= AnimateTiles;
		On_TileDrawing.Update -= TileDrawingUpdate;
		On_Dust.UpdateDust -= UpdateDust;
	}

	static void RainUpdate(On_Rain.orig_Update orig, Rain self) { if (!On) orig(self); }
	static void MakeRain(On_Rain.orig_MakeRain orig) { if (!On) orig(); }
	static void UpdateClouds(On_Cloud.orig_UpdateClouds orig) { if (!On) orig(); }
	static void GoreUpdate(On_Gore.orig_Update orig, Gore self) { if (!On) orig(self); }
	static void AnimateTiles(On_Main.orig_AnimateTiles orig) { if (!On) orig(); }
	static void TileDrawingUpdate(On_TileDrawing.orig_Update orig, TileDrawing self) { if (!On) orig(self); }

	static readonly bool[] frozenDust = new bool[Main.maxDust + 1];
	static readonly Vector2[] dPos = new Vector2[Main.maxDust + 1], dVel = new Vector2[Main.maxDust + 1];
	static readonly float[] dScale = new float[Main.maxDust + 1], dRot = new float[Main.maxDust + 1];
	static readonly int[] dAlpha = new int[Main.maxDust + 1];
	static bool wasOn;

	static void UpdateDust(On_Dust.orig_UpdateDust orig)
	{
		bool on = On;
		if (on && !wasOn)
			for (int i = 0; i < Main.maxDust; i++) frozenDust[i] = Main.dust[i].active && Main.dust[i].customData != StandDustTag;
		if (!on && wasOn) System.Array.Clear(frozenDust, 0, frozenDust.Length);
		wasOn = on;
		if (!on) { orig(); return; }

		for (int i = 0; i < Main.maxDust; i++)
		{
			if (!frozenDust[i]) continue;
			Dust d = Main.dust[i];
			if (!d.active) { frozenDust[i] = false; continue; }
			dPos[i] = d.position; dVel[i] = d.velocity; dScale[i] = d.scale; dRot[i] = d.rotation; dAlpha[i] = d.alpha;
		}
		orig();
		for (int i = 0; i < Main.maxDust; i++)
		{
			if (!frozenDust[i]) continue;
			Dust d = Main.dust[i];
			d.active = true;
			d.position = dPos[i]; d.velocity = dVel[i]; d.scale = dScale[i]; d.rotation = dRot[i]; d.alpha = dAlpha[i];
		}
	}

	public override void OnWorldUnload() { System.Array.Clear(frozenDust, 0, frozenDust.Length); wasOn = false; }
}
