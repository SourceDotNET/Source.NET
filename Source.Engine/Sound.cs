using Source.Common;
using Source.Common.Audio;
using Source.Common.Client;
using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.Filesystem;

namespace Source.Engine;

public static class Sound
{
	static IAudioSystem? AudioSystem => field ??= OptionalSingleton<IAudioSystem>();

	public static bool Initialized => AudioSystem?.IsInitted() ?? false;

	public static void Init() => AudioSystem?.Init();
	public static void Shutdown() => AudioSystem?.Shutdown();
	public static bool IsInitted() => AudioSystem?.IsInitted() ?? false;

	public static void StopAllSounds(bool clear) => AudioSystem?.StopAllSounds(clear);
	public static void Update() => AudioSystem?.Update(null);
	public static void Update(in AudioState audioState) => AudioSystem?.Update(audioState);
	public static void ExtraUpdate() => AudioSystem?.ExtraUpdate();
	public static void ClearBuffer() => AudioSystem?.ClearBuffer();
	public static void BlockSound() => AudioSystem?.BlockSound();
	public static void UnblockSound() => AudioSystem?.UnblockSound();
	public static float GetMasterVolume() => AudioSystem?.GetMasterVolume() ?? 0;
	public static void SoundFade(float percent, float holdtime, float intime, float outtime) => AudioSystem?.SoundFade(percent, holdtime, intime, outtime);
	public static void OnLoadScreen(bool value) => AudioSystem?.OnLoadScreen(value);
	public static void EnableMusic(bool enable) => AudioSystem?.EnableMusic(enable);

	public static int StartSound(in StartSoundParams parms) {
		if (AudioSystem == null)
			return 0;
		StartSoundParams copy = parms;
		return AudioSystem.StartSound(ref copy);
	}
	public static void StopSound(int entnum, int entchannel) => AudioSystem?.StopSound(entnum, entchannel);

	public static float ComputeDelayForSoundtime(double soundtime, ClockSyncIndex syncIndex) => AudioSystem?.ComputeDelayForSoundtime((float)soundtime, syncIndex) ?? 0;

	public static void StopSoundByGuid(int guid) => AudioSystem?.StopSoundByGuid(guid);
	public static float SoundDurationByGuid(int guid) => AudioSystem?.SoundDurationByGuid(guid) ?? 0;
	public static int GetGuidForLastSoundEmitted() => AudioSystem?.GetGuidForLastSoundEmitted() ?? 0;
	public static bool IsSoundStillPlaying(int guid) => AudioSystem?.IsSoundStillPlaying(guid) ?? false;
	public static void GetActiveSounds(List<SndInfo> sndlist) => AudioSystem?.GetActiveSounds(sndlist);
	public static void SetVolumeByGuid(int guid, float fvol) => AudioSystem?.SetVolumeByGuid(guid, fvol);
	public static float GetElapsedTimeByGuid(int guid) => AudioSystem?.GetElapsedTimeByGuid(guid) ?? 0;
	public static bool IsLoopingSoundByGuid(int guid) => AudioSystem?.IsLoopingSoundByGuid(guid) ?? false;
	public static void ReloadSound(ReadOnlySpan<char> sample) => AudioSystem?.ReloadSound(sample);
	public static float GetMono16Samples(ReadOnlySpan<char> name, List<short> sampleList) => AudioSystem?.GetMono16Samples(name, sampleList) ?? 0;

	public static SfxTable? DummySfx(ReadOnlySpan<char> name) => AudioSystem?.DummySfx(name);
	public static SfxTable? PrecacheSound(ReadOnlySpan<char> sample) => AudioSystem?.PrecacheSound(sample);
	public static void PrefetchSound(ReadOnlySpan<char> name, bool playOnce) => AudioSystem?.PrefetchSound(name, playOnce);
	public static void MarkUISound(SfxTable sfx) => AudioSystem?.MarkUISound(sfx);
	public static void ReloadFilesInList(IFileList filesToReload) => AudioSystem?.ReloadFilesInList(filesToReload);

	public static float GetNominalClipDist() => AudioSystem?.GetNominalClipDist() ?? 0;

	public static void MovieStart() => AudioSystem?.MovieStart();
	public static void MovieEnd() => AudioSystem?.MovieEnd();

	public static int GetCurrentStaticSounds(Span<SoundInfo> result, int sizeResult, int entchannel) => AudioSystem?.GetCurrentStaticSounds(result, sizeResult, entchannel) ?? 0;

	public static void GetCurrentlyPlayingMusic(List<MusicSave> list) => AudioSystem?.GetCurrentlyPlayingMusic(list);
	public static void RestartSong(in MusicSave song) => AudioSystem?.RestartSong(in song);

	public static float GetSoundDuration(ReadOnlySpan<char> name) => AudioSystem?.GetSoundDuration(name) ?? 0;
}
