using System.Globalization; // Starlight
using System.Linq;
using Content.Server.Starlight.TTS;
using Content.Server._Starlight.Language;
using Content.Shared.CCVar; // Starlight
using Content.Shared.Chat;
using Content.Shared.CollectiveMind; // Starlight
using Content.Shared.Database;
using Content.Shared.Ghost; // Starlight
using Content.Shared.IdentityManagement;
using Content.Shared.Radio;
using Content.Shared.Radio.Components; // Starlight
using Content.Shared._Starlight.Chat;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Speech;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    private void SendEntitySpeak(
        EntityUid source,
        SpeechMessage originalMessage, // Starlight - string -> SpeechMessage
        ChatTransmitRange range,
        string? nameOverride,
        LanguagePrototype language, // Starlight
        bool hideLog = false,
        bool ignoreActionBlocker = false
        )
    {
        if (!_actionBlocker.CanSpeak(source) && !ignoreActionBlocker)
            return;

        var message = TransformSpeech(source, originalMessage, language); // Starlight-edit: Languages, tts v5.0

        if (message.Text.Length == 0) // Starlight - message -> message.Text
            return;

        var original = message.Text; // Starlight
        var speech = GetSpeechVerb(source, message.Text); // Starlight - message -> message.Text

        // get the entity's apparent name (if no override provided).
        string name;
        if (nameOverride != null)
        {
            name = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            name = nameEv.VoiceName;
            // Check for a speech verb override
            if (nameEv.SpeechVerb != null && ProtoMan.Resolve(nameEv.SpeechVerb, out var proto))
                speech = proto;
        }

        name = FormattedMessage.EscapeText(name);

        // Starlight - Start
        var wrappedMessage = WrapPublicMessage(source, name, message.Text, language: language); // Starlight
        // The chat message obfuscated via language obfuscation.
        var obfuscated = SanitizeInGameICMessage(source, _language.ObfuscateSpeech(message.Text, language), out var emoteStr, true, _configurationManager.GetCVar(CCVars.ChatPunctuation), // Starlight
        (!CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Parent.Name == "en")
        || (CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Name == "en"));
        // The language-obfuscated message wrapped in a "x says y" string.
        var wrappedObfuscated = WrapPublicMessage(source, name, obfuscated, language: language, obfuscated: true);
        // Starlight End

        SendInVoiceRange(ChatChannel.Local, name, message.Text, wrappedMessage, obfuscated, wrappedObfuscated, source, range, languageOverride: language); // Starlight-edit

        var ev = new EntitySpokeEvent(source, message, null, null, false, language); // Starlight-edit - languages
        RaiseLocalEvent(source, ev, true);

        // To avoid logging any messages sent by entities that are not players, like vendors, cloning, etc.
        // Also doesn't log if hideLog is true.
        if (!HasComp<ActorComponent>(source) || hideLog)
            return;

        if (original == message.Text) // Starlight - message -> message.Text
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source} as {name}: {original}."); // Starlight - originalMessage -> original
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source}: {original}."); // Starlight - originalMessage -> original
        }
        else
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source} as {name}, original: {original}, transformed: {message}."); // Starlight - originalMessage -> original
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source}, original: {original}, transformed: {message}."); // Starlight - originalMessage -> original
        }
    }

    private void SendEntityWhisper(
        EntityUid source,
        SpeechMessage message, // Starlight - string -> SpeechMessage
        ChatTransmitRange range,
        RadioChannelPrototype? channel,
        string? nameOverride,
        LanguagePrototype language, // Starlight
        bool hideLog = false,
        bool ignoreActionBlocker = false
        )
    {
        if (!_actionBlocker.CanSpeak(source) && !ignoreActionBlocker)
            return;

        var original = message.Text; // Starlight
        message.Text = FormattedMessage.RemoveMarkupOrThrow(message.Text); // Starlight - restructured
        message = TransformSpeech(source, message, language); // Starlight-edit: Languages, tts v5.0
        if (message.Text.Length == 0) // Starlight - message -> message.Text
            return;

        // get the entity's name by visual identity (if no override provided).
        string nameIdentity = FormattedMessage.EscapeText(nameOverride ?? Identity.Name(source, EntityManager));
        // get the entity's name by voice (if no override provided).
        string name;
        if (nameOverride != null)
        {
            name = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            name = nameEv.VoiceName;
        }
        name = FormattedMessage.EscapeText(name);

        /* Starlight - commented upstream code
        var wrappedMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("entityName", name), ("message", FormattedMessage.EscapeText(message)));

        var wrappedobfuscatedMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("entityName", nameIdentity), ("message", FormattedMessage.EscapeText(obfuscatedMessage)));

        var wrappedUnknownMessage = Loc.GetString("chat-manager-entity-whisper-unknown-wrap-message",
            ("message", FormattedMessage.EscapeText(obfuscatedMessage)));
        */

        var languageObfuscatedMessage = SanitizeInGameICMessage(source, _language.ObfuscateSpeech(message.Text, language), out var emoteStr, true, _configurationManager.GetCVar(CCVars.ChatPunctuation),
        (!CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Parent.Name == "en")
        || (CultureInfo.CurrentCulture.IsNeutralCulture && CultureInfo.CurrentCulture.Name == "en")); // Starlight


        // Far Horizons Start - skip local whisper when using subdermal radio
        var subdermalSpeak = channel != null
            && TryComp<IntrinsicRadioTransmitterComponent>(source, out var subdermalRadio)
            && subdermalRadio.Channels.Contains(channel.ID);

        if (!subdermalSpeak)
        {
            foreach (var (session, data) in GetRecipients(source, WhisperMuffledRange, true)) // Starlight-edit
            {
                if (session.AttachedEntity is not { Valid: true } listener) // Starlight-edit: Languages
                    continue;

                if (MessageRangeCheck(session, data, range) != MessageRangeCheckResult.Full)
                    continue; // Won't get logged to chat, and ghosts are too far away to see the pop-up, so we just won't send it to them.

                // Starlight - Start
                var canUnderstandLanguage = _language.CanUnderstand(listener, language.ID);
                // How the entity perceives the message depends on whether it can understand its language
                var perceivedMessage = canUnderstandLanguage ? message.Text : languageObfuscatedMessage; // Starlight
                var obfuscated = canUnderstandLanguage != true;

                var whisperClearRange = WhisperClearRange;
                var whisperMuffledRange = WhisperMuffledRange;
                if (TryComp<ChatListenerRangeComponent>(listener, out var rangeComp))
                {
                    whisperClearRange = rangeComp.WhisperClearRange;
                    whisperMuffledRange = rangeComp.WhisperMuffledRange;
                }

                // Result is the intermediate message derived from the perceived one via obfuscation
                // Wrapped message is the result wrapped in an "x says y" string
                string result, wrappedMessage;
                if (data.Range <= whisperClearRange || data.Observer)
                {
                    // Scenario 1: the listener can clearly understand the message
                    result = perceivedMessage;
                    wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", name, result, language, obfuscated);
                }
                else if (_examineSystem.InRangeUnOccluded(source, listener, whisperMuffledRange))
                {
                    // Scenario 2: if the listener is too far, they only hear fragments of the message
                    result = ObfuscateMessageReadability(perceivedMessage);
                    wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", nameIdentity, result, language, obfuscated);
                }
                else
                {
                    // Scenario 3: If listener is too far and has no line of sight, they can't identify the whisperer's identity
                    result = ObfuscateMessageReadability(perceivedMessage);
                    wrappedMessage = WrapWhisperMessage(source, "chat-manager-entity-whisper-unknown-wrap-message", string.Empty, result, language, obfuscated);
                }

                _chatManager.ChatMessageToOne(ChatChannel.Whisper, result, wrappedMessage, source, false, session.Channel);
                // Starlight - End
            }
            // Far Horizons End
        }

        /* Starlight - commented upstream code
        foreach (var (session, data) in GetRecipients(source, WhisperMuffledRange))
        {
            EntityUid listener;

            if (session.AttachedEntity is not { Valid: true } playerEntity)
                continue;
            listener = session.AttachedEntity.Value;

            if (MessageRangeCheck(session, data, range) != MessageRangeCheckResult.Full)
                continue; // Won't get logged to chat, and ghosts are too far away to see the pop-up, so we just won't send it to them.

            if (data.Range <= WhisperClearRange || data.Observer)
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, message, wrappedMessage, source, false, session.Channel);
            //If listener is too far, they only hear fragments of the message
            else if (_examineSystem.InRangeUnOccluded(source, listener, WhisperMuffledRange))
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, obfuscatedMessage, wrappedobfuscatedMessage, source, false, session.Channel);
            //If listener is too far and has no line of sight, they can't identify the whisperer's identity
            else
                _chatManager.ChatMessageToOne(ChatChannel.Whisper, obfuscatedMessage, wrappedUnknownMessage, source, false, session.Channel);
        }

        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Whisper, message, wrappedMessage, GetNetEntity(source), null, MessageRangeHideChatForReplay(range)));
        */

        var replayWrap = WrapWhisperMessage(source, "chat-manager-entity-whisper-wrap-message", name, message.Text, language); // Starlight-edit: Languages
        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Whisper, message.Text, replayWrap, GetNetEntity(source), null, MessageRangeHideChatForReplay(range))); // Starlight-edit: Languages

        var ev = new EntitySpokeEvent(source, message, channel, languageObfuscatedMessage, true, language, subdermalSpeak); // Starlight-edit: Languages // Far Horizons edit - suppress local TTS for subdermal radio
        RaiseLocalEvent(source, ev, true);
        if (!hideLog)
            if (original == message.Text) // Starlight
            {
                if (name != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source} as {name}: {original}."); // Starlight - originalMessage -> original
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source}: {original}."); // Starlight - originalMessage -> original
            }
            else
            {
                if (name != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source} as {name}, original: {original}, transformed: {message}."); // Starlight - originalMessage -> original
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source}, original: {original}, transformed: {message}."); // Starlight - originalMessage -> original
            }
    }

    protected override void SendEntityEmote(
        EntityUid source,
        string action,
        ChatTransmitRange range,
        string? nameOverride,
        LanguagePrototype language, // Starlight-edit: Languages
        bool hideLog = false,
        bool checkEmote = true,
        bool ignoreActionBlocker = false,
        NetUserId? author = null
        )
    {
        if (!_actionBlocker.CanEmote(source) && !ignoreActionBlocker)
            return;

        // get the entity's apparent name (if no override provided).
        var ent = Identity.Entity(source, EntityManager);
        string name = FormattedMessage.EscapeText(nameOverride ?? Name(ent));

        // Emotes use Identity.Name, since it doesn't actually involve your voice at all.
        var wrappedMessage = Loc.GetString("chat-manager-entity-me-wrap-message",
            ("entityName", name),
            ("entity", ent),
            ("message", FormattedMessage.RemoveMarkupOrThrow(action)));

        if (checkEmote &&
            !TryEmoteChatInput(source, action))
            return;

        SendInVoiceRange(ChatChannel.Emotes, name, action, wrappedMessage, obfuscated: "", obfuscatedWrappedMessage: "", source, range, author); // Starlight
        if (!hideLog)
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source} as {name}: {action}");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source}: {action}");
    }

    // ReSharper disable once InconsistentNaming
    private void SendLOOC(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        var name = FormattedMessage.EscapeText(Identity.Name(source, EntityManager));

        if (_adminManager.IsAdmin(player))
        {
            if (!_adminLoocEnabled) return;
        }
        else if (!_loocEnabled) return;

        // If crit player LOOC is disabled, don't send the message at all.
        // Starlight edit Start
        var critCheckEvent = new LoocCritCheckEvent(source);
        RaiseLocalEvent(source, critCheckEvent, true);
        if (!_critLoocEnabled && _mobStateSystem.IsCritical(source) && !critCheckEvent.AllowCritLooc)
            // Starlight edit End
            return;

        var wrappedMessage = Loc.GetString("chat-manager-entity-looc-wrap-message",
            ("entityName", name),
            ("message", FormattedMessage.EscapeText(message)));

        SendInVoiceRange(ChatChannel.LOOC, name, message, wrappedMessage,
            obfuscated: string.Empty,
            obfuscatedWrappedMessage: string.Empty, // will be skipped anyway
            source,
            hideChat ? ChatTransmitRange.HideChat : ChatTransmitRange.Normal,
            player.UserId,
            languageOverride: LanguageSystem.Universal); // Starlight

        // Starlight Start: Telephone Looc
        var loocEv = new EntityLoocEvent(source, message);
        RaiseLocalEvent(source, loocEv, true);
        // Starlight End
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"LOOC from {player:Player}: {message}");
    }

    private void SendDeadChat(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        if (!_adminManager.IsAdmin(player) && !_deadChatEnabled)
            return;

        var clients = GetDeadChatClients();
        var playerName = Name(source);
        string wrappedMessage;
        if (_adminManager.IsAdmin(player))
        {
            var prefix = _chatManager.GetAdminTitle(player);// Far Horizons
            wrappedMessage = Loc.GetString("chat-manager-send-admin-dead-chat-wrap-message",
                ("adminChannelName", prefix), // Far Horizons
                ("userName", player.Channel.UserName),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Admin dead chat from {source}: {message}");
        }
        else
        {
            wrappedMessage = Loc.GetString("chat-manager-send-dead-chat-wrap-message",
                ("deadChannelName", Loc.GetString("chat-manager-dead-channel-name")),
                ("playerName", (playerName)),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Dead chat from {source}: {message}");
        }

        _chatManager.ChatMessageToMany(ChatChannel.Dead, message, wrappedMessage, source, hideChat, true, clients.ToList(), author: player.UserId);
    }

    // Starlight(?) start
    private void SendCollectiveMindChat(EntityUid source, string message, CollectiveMindPrototype? collectiveMind)
    {
        if (_mobStateSystem.IsDead(source) || collectiveMind == null || message == "" || !TryComp<CollectiveMindComponent>(source, out var sourceCollectiveMindComp) || !sourceCollectiveMindComp.Minds.ContainsKey(collectiveMind))
            return;

        if (collectiveMind.CanSpeak && !_collectiveMind.CheckCanSpeak(source, collectiveMind))
            return;

        //raise the message event for modifications
        var evMsg = new CollectiveMindMessageAttemptEvent(source, message);
        RaiseLocalEvent(source, evMsg, false);
        if (evMsg.Cancelled)
            return;
        message = evMsg.Message;

        var clients = Filter.Empty();
        var receivers = new List<EntityUid>();
        var mindQuery = EntityQueryEnumerator<CollectiveMindComponent, ActorComponent>();
        while (mindQuery.MoveNext(out var uid, out var collectMindComp, out var actorComp))
        {
            if (_mobStateSystem.IsDead(uid))
                continue;

            if (collectMindComp.Minds.ContainsKey(collectiveMind))
            {
                clients.AddPlayer(actorComp.PlayerSession);
                receivers.Add(uid);
            }
        }

        //add ghosts that have ghost hearing on
        var ghostQuery = EntityQueryEnumerator<GhostHearingComponent, ActorComponent>();
        while (ghostQuery.MoveNext(out var uid, out var ghostComp, out var actorComp))
        {
            clients.AddPlayer(actorComp.PlayerSession);
            receivers.Add(uid);
        }

        var Number = $"{sourceCollectiveMindComp.Minds[collectiveMind].MindId}";

        var admins = _adminManager.ActiveAdmins
            .Select(p => p.Channel);
        string messageWrap;
        string adminMessageWrap;


        messageWrap = Loc.GetString("collective-mind-chat-wrap-message",
            ("message", FormattedMessage.EscapeText(message)),
            ("channel", collectiveMind.LocalizedName),
            ("number", Number));

        adminMessageWrap = Loc.GetString("fh-collective-mind-chat-wrap-message-admin",
            ("source", source),
            ("message", FormattedMessage.EscapeText(message)));

        if (collectiveMind.ShowNames)
            messageWrap = adminMessageWrap;

        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"CollectiveMind chat from {ToPrettyString(source):Player}: {FormattedMessage.EscapeText(message)}");

        _chatManager.ChatMessageToManyFiltered(clients,
            ChatChannel.CollectiveMind,
            FormattedMessage.EscapeText(message),
            messageWrap,
            source,
            false,
            true,
            collectiveMind.Color);

        // FOR ADMINS
        _chatManager.ChatMessageToMany(ChatChannel.CollectiveMind,
            FormattedMessage.EscapeText(message),
            adminMessageWrap,
            source,
            false,
            true,
            admins,
            collectiveMind.Color);

        //raise event so TTS and other related things work
        var ev = new CollectiveMindSpokeEvent
        {
            Source = source,
            Message = message,
            Receivers = receivers.ToArray()
        };
        RaiseLocalEvent(source, ev, true);
    }
    // Starlight(?) end
}
