using System;
using System.Reflection;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace TBARX.Common;

public class TimeStopAudio : ModSystem
{
	static bool audioFrozen;
	static object soundPlayer;
	static MethodInfo spPause, spResume;

	public override void Load()
	{
		if (Main.dedServ) return;
		On_Main.UpdateAudio += UpdateAudio;
		On_LegacyAudioSystem.ResumeAll += SkipResumeAll;
		On_LegacyAudioSystem.UpdateCommonTrack += SkipCommonTrack;
		On_LegacyAudioSystem.UpdateAmbientCueState += SkipAmbientCue;
		On_LegacyAudioSystem.UpdateAmbientCueTowardStopping += SkipAmbientCueStopping;
		On_LegacyAudioSystem.Update += SkipAudioUpdate;
		Terraria.GameContent.Ambience.On_AmbienceServer.Update += SkipAmbience;

		try
		{
			var f = typeof(SoundEngine).GetField("SoundPlayer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			var p = typeof(SoundEngine).GetProperty("SoundPlayer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			Type t = f?.FieldType ?? p?.PropertyType;
			spPause = t?.GetMethod("PauseAll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			spResume = t?.GetMethod("ResumeAll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			soundGetter = () => f != null ? f.GetValue(null) : p?.GetValue(null);
		}
		catch (Exception e) { Mod.Logger.Warn("Time stop audio: SoundPlayer unavailable (" + e.Message + ")"); }
	}

	static Func<object> soundGetter;

	public override void Unload()
	{
		On_Main.UpdateAudio -= UpdateAudio;
		On_LegacyAudioSystem.ResumeAll -= SkipResumeAll;
		On_LegacyAudioSystem.UpdateCommonTrack -= SkipCommonTrack;
		On_LegacyAudioSystem.UpdateAmbientCueState -= SkipAmbientCue;
		On_LegacyAudioSystem.UpdateAmbientCueTowardStopping -= SkipAmbientCueStopping;
		On_LegacyAudioSystem.Update -= SkipAudioUpdate;
		Terraria.GameContent.Ambience.On_AmbienceServer.Update -= SkipAmbience;
		audioFrozen = false;
	}

	static bool Want => TimeStopSystem.Frozen && !Main.gameMenu;

	static void UpdateAudio(On_Main.orig_UpdateAudio orig, Main self)
	{
		orig(self);
		bool want = Want;
		if (want && !audioFrozen) Freeze();
		else if (!want && audioFrozen) Unfreeze();
		if (audioFrozen) Main.audioSystem?.PauseAll();
	}

	static void Freeze()
	{
		audioFrozen = true;
		try
		{
			Main.audioSystem?.PauseAll();
			soundPlayer = soundGetter?.Invoke();
			if (soundPlayer != null) spPause?.Invoke(soundPlayer, null);
			StandSounds.ResumeTracked();
		}
		catch (Exception e) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Time stop audio (pause): " + e.Message); }
	}

	static void Unfreeze()
	{
		audioFrozen = false;
		try
		{
			soundPlayer = soundGetter?.Invoke();
			if (soundPlayer != null) spResume?.Invoke(soundPlayer, null);
		}
		catch (Exception e) { ModContent.GetInstance<TBARXMod>().Logger.Warn("Time stop audio (resume): " + e.Message); }
	}

	public override void OnWorldUnload() { if (audioFrozen) Unfreeze(); }

	static void SkipResumeAll(On_LegacyAudioSystem.orig_ResumeAll orig, LegacyAudioSystem self) { if (!audioFrozen) orig(self); }
	static void SkipCommonTrack(On_LegacyAudioSystem.orig_UpdateCommonTrack orig, LegacyAudioSystem self, bool active, int i, float totalVolume, ref float tempFade)
	{ if (!audioFrozen) orig(self, active, i, totalVolume, ref tempFade); }
	static void SkipAmbientCue(On_LegacyAudioSystem.orig_UpdateAmbientCueState orig, LegacyAudioSystem self, int i, bool gameIsActive, ref float trackVolume, float systemVolume)
	{ if (!audioFrozen) orig(self, i, gameIsActive, ref trackVolume, systemVolume); }
	static void SkipAmbientCueStopping(On_LegacyAudioSystem.orig_UpdateAmbientCueTowardStopping orig, LegacyAudioSystem self, int i, float stoppingSpeed, ref float trackVolume, float systemVolume)
	{ if (!audioFrozen) orig(self, i, stoppingSpeed, ref trackVolume, systemVolume); }
	static void SkipAudioUpdate(On_LegacyAudioSystem.orig_Update orig, LegacyAudioSystem self) { if (!audioFrozen) orig(self); }
	static void SkipAmbience(Terraria.GameContent.Ambience.On_AmbienceServer.orig_Update orig, Terraria.GameContent.Ambience.AmbienceServer self) { if (!audioFrozen) orig(self); }
}
