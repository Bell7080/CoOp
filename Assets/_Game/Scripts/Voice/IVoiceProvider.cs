using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace CoOpHorror.Voice
{
    public enum VoiceState { Off, Connecting, On, Unavailable }

    // Near: everyone around the speaker. Radio: only sent while a radio is keyed.
    public enum VoicePath { Near, Radio }

    // One remote player's live voice on one path, played by an ordinary AudioSource the game places and filters.
    public sealed class VoiceFeed
    {
        public string PlayerId;
        public VoicePath Path;
        public AudioSource Source;
        public Func<bool> Speaking;
    }

    // Carries microphones between the players of a room. It knows nothing about the game: who hears whom and how it
    // sounds is VoiceMix's job (Docs/VOICE.md). Nothing is recorded or stored.
    public interface IVoiceProvider
    {
        VoiceState State { get; }
        string Problem { get; }              // GameText key while Unavailable
        string SelfId { get; }
        bool SelfSpeaking { get; }
        IReadOnlyList<VoiceFeed> Feeds { get; }
        Task JoinAsync(string room);
        Task LeaveAsync();
        void Transmit(bool near, bool radio); // both off: the microphone is muted at the source
        void Place(Vector3 mouth, Vector3 ear, Vector3 forward, Vector3 up);
        IReadOnlyList<string> Microphones { get; }
        string Microphone { get; }
        void UseMicrophone(string name);
    }
}
