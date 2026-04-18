using System;
using System.Collections.Generic;

using Dalamud.Plugin.Ipc;

namespace CustomizePlusHelper;

// ── Type aliases ──────────────────────────────────────────────────────────────
// Mirror the Customize+ IPC tuple shapes without a direct assembly reference.

/// <summary>
/// One character assignment inside a profile.
/// (Name, WorldId, CharacterType, CharacterSubType)
/// CharacterType: 1=Player, 2=Owned, 4=NPC, 5=Retainer
/// </summary>
public record struct CpCharacter(string Name, ushort WorldId, byte CharacterType, ushort CharacterSubType);

/// <summary>
/// A Customize+ profile as returned by Profile.GetList.
/// (UniqueId, Name, VirtualPath, Characters, Priority, IsEnabled)
/// </summary>
public record CpProfile(
    Guid         UniqueId,
    string       Name,
    string       VirtualPath,
    List<CpCharacter> Characters,
    int          Priority,
    bool         IsEnabled);

/// <summary>
/// Customize+ IPC error codes.
/// </summary>
public enum CpErrorCode
{
    Success          = 0,
    InvalidCharacter = 1,
    CorruptedProfile = 2,
    ProfileNotFound  = 3,
    InvalidArgument  = 4,
    UnknownError     = 255,
}

// ── IPC wrapper ───────────────────────────────────────────────────────────────

/// <summary>
/// Thin wrapper around all Customize+ IPC call gates.
/// All methods are safe to call when Customize+ is not loaded — they return
/// failure values rather than throwing.
/// </summary>
public sealed class CustomizePlusIpc : IDisposable
{
    // ── General ───────────────────────────────────────────────────────────────
    private readonly ICallGateSubscriber<(int, int)>?
        _getApiVersion;

    // ── Profile ───────────────────────────────────────────────────────────────

    // Returns: IList<(Guid UniqueId, string Name, string VirtualPath,
    //                 List<(string, ushort, byte, ushort)> Characters,
    //                 int Priority, bool IsEnabled)>
    private readonly ICallGateSubscriber<
        IList<(Guid, string, string, List<(string, ushort, byte, ushort)>, int, bool)>>?
        _profileGetList;

    private readonly ICallGateSubscriber<Guid, int>?  _profileEnable;
    private readonly ICallGateSubscriber<Guid, int>?  _profileDisable;

    // Returns: (ErrorCode, ActiveProfileId?)
    private readonly ICallGateSubscriber<ushort, (int, Guid?)>?
        _profileGetActiveOnCharacter;

    // ── ctor / dispose ────────────────────────────────────────────────────────

    public CustomizePlusIpc()
    {
        var pi = Plugin.PluginInterface;
        try { _getApiVersion            = pi.GetIpcSubscriber<(int, int)>("CustomizePlus.General.GetApiVersion"); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] IPC: GetApiVersion unavailable"); }

        try { _profileGetList           = pi.GetIpcSubscriber<IList<(Guid, string, string, List<(string, ushort, byte, ushort)>, int, bool)>>("CustomizePlus.Profile.GetList"); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] IPC: Profile.GetList unavailable"); }

        try { _profileEnable            = pi.GetIpcSubscriber<Guid, int>("CustomizePlus.Profile.Enable"); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] IPC: Profile.Enable unavailable"); }

        try { _profileDisable           = pi.GetIpcSubscriber<Guid, int>("CustomizePlus.Profile.Disable"); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] IPC: Profile.Disable unavailable"); }

        try { _profileGetActiveOnCharacter = pi.GetIpcSubscriber<ushort, (int, Guid?)>("CustomizePlus.Profile.GetActiveProfileIdOnCharacter"); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] IPC: Profile.GetActiveProfileIdOnCharacter unavailable"); }
    }

    public void Dispose() { /* ICallGateSubscriber has no IDisposable */ }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>Returns true if Customize+ IPC appears to be available.</summary>
    public bool IsAvailable => _getApiVersion != null;

    /// <summary>Returns the C+ API version as (breaking, feature), or (-1,-1) on failure.</summary>
    public (int Breaking, int Feature) GetApiVersion()
    {
        try { return _getApiVersion?.InvokeFunc() ?? (-1, -1); }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] GetApiVersion failed"); return (-1, -1); }
    }

    /// <summary>
    /// Returns all profiles known to Customize+, mapped to <see cref="CpProfile"/>.
    /// Returns an empty list if C+ is not loaded or the call fails.
    /// </summary>
    public List<CpProfile> GetProfileList()
    {
        try
        {
            var raw = _profileGetList?.InvokeFunc();
            if (raw == null) return [];

            var result = new List<CpProfile>(raw.Count);
            foreach (var (uid, name, vpath, chars, priority, enabled) in raw)
            {
                var charList = new List<CpCharacter>(chars?.Count ?? 0);
                if (chars != null)
                    foreach (var (cname, cworld, ctype, csub) in chars)
                        charList.Add(new CpCharacter(cname, cworld, ctype, csub));
                result.Add(new CpProfile(uid, name, vpath, charList, priority, enabled));
            }
            return result;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "[CPHelper] GetProfileList failed");
            return [];
        }
    }

    /// <summary>
    /// Enables the profile with the given unique ID.
    /// Returns <see cref="CpErrorCode.Success"/> on success.
    /// </summary>
    public CpErrorCode EnableProfile(Guid uniqueId)
    {
        try
        {
            var code = _profileEnable?.InvokeFunc(uniqueId) ?? (int)CpErrorCode.UnknownError;
            return (CpErrorCode)code;
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] EnableProfile failed"); return CpErrorCode.UnknownError; }
    }

    /// <summary>
    /// Disables the profile with the given unique ID.
    /// Returns <see cref="CpErrorCode.Success"/> on success.
    /// </summary>
    public CpErrorCode DisableProfile(Guid uniqueId)
    {
        try
        {
            var code = _profileDisable?.InvokeFunc(uniqueId) ?? (int)CpErrorCode.UnknownError;
            return (CpErrorCode)code;
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] DisableProfile failed"); return CpErrorCode.UnknownError; }
    }

    /// <summary>
    /// Returns the active profile ID on a character by game object index,
    /// or null if none is active.
    /// </summary>
    public Guid? GetActiveProfileOnCharacter(ushort gameObjectIndex)
    {
        try
        {
            var (_, id) = _profileGetActiveOnCharacter?.InvokeFunc(gameObjectIndex) ?? (0, null);
            return id;
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, "[CPHelper] GetActiveProfileOnCharacter failed"); return null; }
    }
}
