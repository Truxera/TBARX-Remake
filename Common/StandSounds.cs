using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using ReLogic.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace TBARX.Common;

public class StandSounds : ModSystem
{
	static readonly List<SlotId> tracked = new();
	static readonly List<(SlotId id, Vector2 pos)> placed = new();
	static readonly Stopwatch clock = Stopwatch.StartNew();
	static uint lastCount;
	static long lastAdvanceMs;
	static bool paused;
	const long PauseAfterMs = 250;

	static readonly Dictionary<SlotId, (long start, long dur)> fades = new();

	public static void FadeOut(SlotId id, float seconds)
	{
		if (Main.dedServ || !id.IsValid) return;
		fades[id] = (clock.ElapsedMilliseconds, Math.Max(1L, (long)(seconds * 1000f)));
	}

	static float FadeMul(SlotId id)
	{
		if (!fades.TryGetValue(id, out var f)) return 1f;
		return MathHelper.Clamp(1f - (clock.ElapsedMilliseconds - f.start) / (float)f.dur, 0f, 1f);
	}

	public static SlotId Play(SoundStyle style, Vector2? pos = null)
	{
		if (Main.dedServ) return SlotId.Invalid;
		float vol = pos.HasValue ? Regional(pos.Value) : 1f;
		if (pos.HasValue && vol <= 0.01f) return SlotId.Invalid;
		SlotId id = SoundEngine.PlaySound(style, null);
		if (!id.IsValid) return id;
		tracked.Add(id);
		if (pos.HasValue)
		{
			placed.Add((id, pos.Value));
			if (SoundEngine.TryGetActiveSound(id, out var snd)) snd.Volume = vol;
		}
		return id;
	}

	public static float Regional(Vector2 p)
	{
		if (Main.dedServ) return 0f;
		float w = Main.screenWidth / Main.GameViewMatrix.Zoom.X, h = Main.screenHeight / Main.GameViewMatrix.Zoom.Y;
		Vector2 tl = Main.screenPosition + new Vector2(Main.screenWidth - w, Main.screenHeight - h) * 0.5f;
		float dx = System.Math.Max(0f, System.Math.Max(tl.X - p.X, p.X - (tl.X + w)));
		float dy = System.Math.Max(0f, System.Math.Max(tl.Y - p.Y, p.Y - (tl.Y + h)));
		float d = (float)System.Math.Sqrt(dx * dx + dy * dy);
		float t = MathHelper.Clamp(1f - d / (Main.screenWidth * 1.25f), 0f, 1f);
		return t * t;
	}

	public override void Load() { if (!Main.dedServ) Main.OnTickForThirdPartySoftwareOnly += Tick; }
	public override void Unload() { Main.OnTickForThirdPartySoftwareOnly -= Tick; tracked.Clear(); placed.Clear(); fades.Clear(); }
	public override void OnWorldUnload() { tracked.Clear(); placed.Clear(); fades.Clear(); paused = false; }

	static void Tick()
	{
		long now = clock.ElapsedMilliseconds;
		for (int i = placed.Count - 1; i >= 0; i--)
		{
			if (!SoundEngine.TryGetActiveSound(placed[i].id, out var snd)) { placed.RemoveAt(i); continue; }
			snd.Volume = Regional(placed[i].pos) * FadeMul(placed[i].id);
		}
		if (fades.Count > 0)
		{
			var done = new List<SlotId>();
			foreach (var kv in fades)
			{
				if (!SoundEngine.TryGetActiveSound(kv.Key, out var snd)) { done.Add(kv.Key); continue; }
				float m = FadeMul(kv.Key);
				bool isPlaced = placed.Exists(x => x.id == kv.Key);
				if (!isPlaced) snd.Volume = m;
				if (m <= 0f) { snd.Stop(); done.Add(kv.Key); }
			}
			foreach (var k in done) fades.Remove(k);
		}
		if (Main.GameUpdateCount != lastCount || Main.gameMenu)
		{
			lastCount = Main.GameUpdateCount;
			lastAdvanceMs = now;
			if (paused) { SetAll(false); paused = false; }
			return;
		}
		if (!paused && now - lastAdvanceMs > PauseAfterMs) { SetAll(true); paused = true; }
	}

	public static void ResumeTracked() { if (!paused) SetAll(false); }

	static void SetAll(bool pause)
	{
		for (int i = tracked.Count - 1; i >= 0; i--)
		{
			if (!SoundEngine.TryGetActiveSound(tracked[i], out var snd)) { tracked.RemoveAt(i); continue; }
			if (pause) snd.Pause(); else snd.Resume();
		}
	}
}
