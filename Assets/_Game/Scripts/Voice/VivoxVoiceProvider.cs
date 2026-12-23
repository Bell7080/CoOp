using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace CoOpHorror.Voice
{
    // Voice over Unity's Vivox service. Two channels per room: a positional one the service itself cuts off at
    // earshot, and a group one that only carries keyed radios. Until Vivox is switched on for the project in the
    // Unity dashboard there are no credentials: then it never starts, and the game runs on without voice.
    public sealed class VivoxVoiceProvider : IVoiceProvider
    {
        private readonly List<VoiceFeed> feeds = new();
        private readonly Dictionary<VivoxParticipant, VoiceFeed> byParticipant = new();
        private VivoxParticipant self;
        private string near, radio;
        private bool hooked, sendNear, sendRadio;
        private int sent = -1;

        public VoiceState State { get; private set; } = VoiceState.Off;
        public string Problem { get; private set; } = "";
        public string SelfId => Service != null && Service.IsLoggedIn ? Service.SignedInPlayerId ?? "" : "";
        public bool SelfSpeaking => State == VoiceState.On && sent > 0 && self != null && self.SpeechDetected;
        public IReadOnlyList<VoiceFeed> Feeds => feeds;

        private static IVivoxService Service =>
            UnityServices.State == ServicesInitializationState.Initialized ? VivoxService.Instance : null;

        // The credentials the editor fetched from the dashboard. Starting Vivox without them logs errors of its own.
        private static bool HasCredentials(IVivoxService service)
        {
            var property = service.GetType().GetProperty("HaveVivoxCredentials", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property == null || property.GetValue(service) is true;
        }

        public async Task JoinAsync(string room)
        {
            var service = Service;
            if (service == null || !HasCredentials(service) || !AuthenticationService.Instance.IsSignedIn)
            {
                State = VoiceState.Unavailable;
                Problem = "voice.notEnabled";
                return;
            }
            State = VoiceState.Connecting;
            Problem = "";
            try
            {
                if (service.InitializationState != VivoxInitializationState.Initialized)
                    await service.InitializeAsync(new VivoxConfigurationOptions { DisableAudioDucking = true });
                Hook(service);
                if (!service.IsLoggedIn) await service.LoginAsync(new LoginOptions { EnableTTS = false });
                if (!service.IsLoggedIn) throw new InvalidOperationException("Vivox login refused");
                service.EnableAcousticEchoCancellation();
                sent = -1;
                service.MuteInputDevice(); // (nothing leaves the microphone before the rules say so)
                near = "near-" + room;
                radio = "radio-" + room;
                // Full volume up to earshot, nothing past it: the falloff itself is the game's (VoiceMix).
                var reach = Mathf.CeilToInt(Gameplay.VoiceRouting.ProximityRange) + 1;
                await service.JoinPositionalChannelAsync(near, ChatCapability.AudioOnly,
                    new Channel3DProperties(reach, reach, 1f, AudioFadeModel.LinearByDistance));
                await service.JoinGroupChannelAsync(radio, ChatCapability.AudioOnly);
                State = VoiceState.On;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Voice chat could not start: " + error.Message);
                await LeaveAsync();
                State = VoiceState.Unavailable;
                Problem = "voice.failed";
            }
        }

        public async Task LeaveAsync()
        {
            State = VoiceState.Off;
            foreach (var p in byParticipant.Keys.ToArray()) Drop(p);
            self = null;
            near = radio = null;
            sent = -1;
            var service = Service;
            if (service == null || !service.IsLoggedIn) return;
            try { service.MuteInputDevice(); await service.LeaveAllChannelsAsync(); }
            catch (Exception error) { Debug.LogWarning("Voice chat could not leave cleanly: " + error.Message); }
        }

        private void Hook(IVivoxService service)
        {
            if (hooked) return;
            hooked = true;
            service.ParticipantAddedToChannel += Add;
            service.ParticipantRemovedFromChannel += Drop;
            service.ConnectionFailedToRecover += () => { State = VoiceState.Unavailable; Problem = "voice.failed"; };
        }

        private void Add(VivoxParticipant p)
        {
            if (p.IsSelf) { if (p.ChannelName == near) self = p; return; }
            if (byParticipant.ContainsKey(p) || (p.ChannelName != near && p.ChannelName != radio)) return;
            p.CreateVivoxParticipantTap("Voice " + p.ChannelName);
            if (p.ParticipantTapAudioSource == null) return;
            var feed = new VoiceFeed
            {
                PlayerId = p.PlayerId, Path = p.ChannelName == near ? VoicePath.Near : VoicePath.Radio,
                Source = p.ParticipantTapAudioSource, Speaking = () => p.SpeechDetected,
            };
            UnityEngine.Object.DontDestroyOnLoad(feed.Source.gameObject);
            byParticipant[p] = feed;
            feeds.Add(feed);
        }

        private void Drop(VivoxParticipant p)
        {
            if (!byParticipant.Remove(p, out var feed)) return;
            feeds.Remove(feed);
            p.DestroyVivoxParticipantTap();
        }

        public void Transmit(bool onNear, bool onRadio)
        {
            sendNear = onNear;
            sendRadio = onRadio;
            var service = Service;
            var want = (sendNear ? 1 : 0) + (sendRadio ? 2 : 0);
            if (State != VoiceState.On || service == null || want == sent) return;
            sent = want;
            if (want == 0) service.MuteInputDevice(); else service.UnmuteInputDevice();
            _ = Guard(want switch
            {
                0 => service.SetChannelTransmissionModeAsync(TransmissionMode.None),
                1 => service.SetChannelTransmissionModeAsync(TransmissionMode.Single, near),
                2 => service.SetChannelTransmissionModeAsync(TransmissionMode.Single, radio),
                _ => service.SetChannelTransmissionModeAsync(TransmissionMode.All),
            });
        }

        public void Place(Vector3 mouth, Vector3 ear, Vector3 forward, Vector3 up)
        {
            if (State == VoiceState.On && Service != null) Service.Set3DPosition(mouth, ear, forward, up, near, false);
        }

        public IReadOnlyList<string> Microphones =>
            State == VoiceState.On && Service != null ? Service.AvailableInputDevices.Select(d => d.DeviceName).ToArray() : Array.Empty<string>();

        public string Microphone => State == VoiceState.On && Service?.ActiveInputDevice != null ? Service.ActiveInputDevice.DeviceName : "";

        public void UseMicrophone(string name)
        {
            if (State != VoiceState.On || Service == null) return;
            var device = Service.AvailableInputDevices.FirstOrDefault(d => d.DeviceName == name);
            if (device != null) _ = Guard(Service.SetActiveInputDeviceAsync(device));
        }

        private async Task Guard(Task task)
        {
            try { await task; }
            catch (Exception error) { sent = -1; Debug.LogWarning("Voice chat: " + error.Message); }
        }
    }
}
