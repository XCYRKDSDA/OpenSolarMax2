using FMOD;
using FMOD.Studio;
using OpenSolarMax.Game.Utils;
using FmodStudioSystem = FMOD.Studio.System;

namespace OpenSolarMax.Game.Audio;

public interface IAudioBusController
{
    float Volume { get; set; }

    bool Paused { get; set; }
}

internal sealed class AudioBusController(FmodStudioSystem system, string busPath)
    : IAudioBusController
{
    private Bus? _bus;
    private float _volume = 1f;
    private bool _paused;

    // 缓存句柄可能随 bank 卸载而失效，因此使用时需要重新校验。
    // 返回 false 仅表示当前没有任何 bank，尚不能解析总线；
    // 已加载 bank 却找不到总线属于配置错误，仍会抛出异常。
    private bool TryGetBus(out Bus bus)
    {
        if (_bus is { } cached && cached.isValid())
        {
            bus = cached;
            return true;
        }

        _bus = null;
        var result = system.getBus(busPath, out bus);
        if (result == RESULT.OK)
        {
            // 补用句柄失效期间保存的目标状态，再缓存新句柄。
            FmodException.Check(bus.setVolume(_volume));
            FmodException.Check(bus.setPaused(_paused));
            _bus = bus;
            return true;
        }

        if (result == RESULT.ERR_EVENT_NOTFOUND)
        {
            FmodException.Check(system.getBankCount(out var bankCount));
            if (bankCount == 0)
                // 启动阶段允许 bank 尚未加载，后续访问时再解析。
                return false;
        }

        throw new FmodException(result);
    }

    public float Volume
    {
        get
        {
            if (!TryGetBus(out var bus))
                return _volume;

            FmodException.Check(bus.getVolume(out var volume));
            return volume;
        }
        set
        {
            _volume = value;
            if (TryGetBus(out var bus))
                FmodException.Check(bus.setVolume(value));
        }
    }

    public bool Paused
    {
        get
        {
            if (!TryGetBus(out var bus))
                return _paused;

            FmodException.Check(bus.getPaused(out var paused));
            return paused;
        }
        set
        {
            _paused = value;
            if (TryGetBus(out var bus))
                FmodException.Check(bus.setPaused(value));
        }
    }
}

public sealed record AudioBusControllers(
    IAudioBusController Music,
    IAudioBusController LevelSFX,
    IAudioBusController UISFX
);
