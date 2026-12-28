namespace NetoRemote.Core.Audio;

public sealed record VolumeState(int LevelPercent, bool IsMuted);

public interface IVolumeService
{
    VolumeState GetState();
    VolumeState SetVolume(int percent);
    VolumeState AdjustVolume(int deltaPercent);
    VolumeState SetMute(bool muted);
    VolumeState ToggleMute();
}
