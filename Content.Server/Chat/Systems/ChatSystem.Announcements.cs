using Content.Server.Starlight.TTS;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Station.Components;
using Content.Shared._Starlight.Speech;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <inheritdoc />
    public override void DispatchGlobalAnnouncement(
        SpeechMessage message, // Starlight - string -> SpeechMessage
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null,
        EntityUid? speaker = null // Starlight - add speaker info
        )
    {
        sender ??= _factions.GetAnnouncerSender(); // Far Horizons

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Far Horizons - message -> message.Text
        _chatManager.ChatMessageToAll(ChatChannel.Radio, message.Text, wrappedMessage, default, false, true, colorOverride); // Far Horizons - message -> message.Text
        if (playSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, Filter.Broadcast(), true, AudioParams.Default.WithVolume(-2f));
        }
        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            Message = message,
            Receivers = Filter.Broadcast(),
            SpeakerUid = speaker.HasValue ? GetNetEntity(speaker.Value) : null,
            AnnouncementSound = announcementSound,
        });
        // Starlight end
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Global station announcement from {sender}: {message.Text}"); // Far Horizons - message -> message.Text
    }

    /// <inheritdoc />
    public override void DispatchFilteredAnnouncement(
        Filter filter,
        SpeechMessage message, // Starlight - string -> SpeechMessage
        EntityUid? source = null,
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null)
    {
        sender ??= _factions.GetAnnouncerSender(); // Far Horizons

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Far Horizons - message -> message.Text
        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message.Text, wrappedMessage, source ?? default, false, true, colorOverride); // Far Horizons - message -> message.Text
        if (playSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, filter, true, AudioParams.Default.WithVolume(-2f));
        }
        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = announcementSound,
            Message = message,
            Receivers = filter
        });
        // Starlight end
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Station Announcement from {sender}: {message.Text}"); // Far Horizons - message -> message.Text
    }

    /// <inheritdoc />
    public override void DispatchStationAnnouncement(
        EntityUid source,
        SpeechMessage message, // Starlight - string -> SpeechMessage
        string? sender = null,
        bool playDefaultSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null)
    {
        sender ??= _factions.GetAnnouncerSender(); // Far Horizons

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message.Text))); // Far Horizons - message -> message.Text
        var station = _stationSystem.GetOwningStation(source);

        if (station == null)
        {
            // you can't make a station announcement without a station
            return;
        }

        if (!TryComp<StationDataComponent>(station, out var stationDataComp)) return;

        var filter = _stationSystem.GetInStation(stationDataComp);

        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message.Text, wrappedMessage, source, false, true, colorOverride); // Far Horizons - message -> message.Text

        if (playDefaultSound)
        {
            _audio.PlayGlobal(announcementSound ?? DefaultAnnouncementSound, filter, true, AudioParams.Default.WithVolume(-2f));
        }

        // Starlight start
        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = announcementSound,
            Message = message,
            Receivers = filter
        });
        // Starlight end

        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Station Announcement on {station} from {sender}: {message.Text}"); // Far Horizons - message -> message.Text
    }

    /// Starlight Start:
    /// <summary>
    /// Dispatches an announcement from the Communications Console, replacing the default announcement.
    /// </summary>
    /// <param name="source">The entity making the announcement (Communications Console entity)</param>
    /// <param name="message">The contents of the message</param>
    /// <param name="sender">The sender name</param>
    /// <param name="playSound">Play the announcement sound</param>
    /// <param name="announcementSound">Sound to play</param>
    /// <param name="colorOverride">Optional color for the announcement message</param>
    public void DispatchCommunicationsConsoleAnnouncement(
        EntityUid source,
        string message,
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        EntityUid? speaker = null,
        Color? colorOverride = null)
    {
        sender ??= _factions.GetAnnouncerSender(); // Far Horizons

        var wrappedMessage = Loc.GetString("chat-manager-sender-announcement-wrap-message", ("sender", sender), ("message", FormattedMessage.EscapeText(message)));

        var station = _stationSystem.GetOwningStation(source);

        if (station == null)
        {
            // you can't make a communications console announcement without a station
            return;
        }

        if (!TryComp<StationDataComponent>(station, out var stationDataComp)) return;

        var filter = _stationSystem.GetInStation(stationDataComp);

        // Custom behavior: For example, change the chat channel or message formatting here if needed
        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, message, wrappedMessage, source, false, true, colorOverride);

        if (playSound)
        {
            var commsConsoleSound = announcementSound ?? new SoundPathSpecifier("/Audio/_Starlight/Announcements/announce2.ogg");
            var resolvedSound = _audio.ResolveSound(commsConsoleSound);
            _audio.PlayGlobal(resolvedSound, filter, true, AudioParams.Default.WithVolume(-2f));
        }

        RaiseLocalEvent(new AnnouncementSpokeEvent
        {
            AnnouncementSound = announcementSound,
            Message = message,
            SpeakerUid = speaker.HasValue ? GetNetEntity(speaker.Value) : null,
            Receivers = filter
        });

        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Communications Console Announcement on {station} from {sender}: {message}");
    }

    // Starlight End
}
