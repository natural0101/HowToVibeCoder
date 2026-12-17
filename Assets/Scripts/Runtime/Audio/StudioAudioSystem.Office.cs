using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Audio
{
    public sealed partial class StudioAudioSystem
    {
        // Keep the 2D department beds. These are close, mono details at real
        // work surfaces. No ambient event borrows a combat or UI voice.
        private readonly LocalDetail _intake = new("rack_intake", .29f, 10.5f, 0f, 0f);
        private readonly LocalDetail _printer = new("duplex", .33f, 8f, .8f, 26f);
        private readonly LocalDetail _espresso = new("steam", .2f, 7.5f, 1.8f, 37f);
        private readonly LocalDetail _paper = new("file_tray", .33f, 5.8f, .35f, 15f);
        private LocalDetail[] _details;
        private int _roomFloor;
        private float _roomTick;
        private readonly AudioSource[] _keystrokes = new AudioSource[4];
        private readonly AudioClip[] _switches = new AudioClip[4];
        private int _strokeCursor, _variant;

        private AudioSource LocalSource(string label, bool loop, float radius)
        {
            var source = CreateSource("Office_" + label, loop, true);
            source.priority = 184;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
            source.minDistance = .94f;
            source.maxDistance = radius;
            source.volume = 0f;
            source.spread = loop ? 57f : 24f;
            return source;
        }

        private sealed class LocalDetail
        {
            private readonly string _name;
            private readonly float _gain, _radius, _lead, _period;
            private readonly List<Vector3> _sites = new();
            private AudioSource _speaker;
            private float _level, _next, _target;
            private int _site = -1;

            public LocalDetail(string name, float gain, float radius, float lead, float period)
            {
                _name = name;
                _gain = gain;
                _radius = radius;
                _lead = lead;
                _period = period;
            }

            public void Add(Transform anchor, float height)
            {
                if (!anchor || !anchor.gameObject.activeInHierarchy) return;
                Vector3 p = anchor.position;
                p.y = height;
                _sites.Add(p);
            }

            public void Clear(StudioAudioSystem studio)
            {
                if (_speaker) studio.StopSource(_speaker);
                _sites.Clear();
                _site = -1;
                _level = _target = 0f;
                _next = _lead;
            }

            public void Pause(StudioAudioSystem studio) => studio.PauseSource(_speaker);

            // One voice per device family. Hysteresis keeps a row of racks from
            // teleporting the fan across the stereo field on every head turn.
            public void Locate(StudioAudioSystem studio, Vector3 ear)
            {
                int closest = -1;
                float distance = _radius;
                for (int i = 0; i < _sites.Count; i++)
                {
                    float d = Vector3.Distance(_sites[i], ear);
                    if (i == _site) d -= .85f;
                    if (d >= distance) continue;
                    closest = i;
                    distance = d;
                }
                if (closest != _site && (_period == 0f || !_speaker || !_speaker.isPlaying))
                {
                    _target = 0f;
                    if (_level > 0) return;
                    _site = closest;
                }
                if (_site < 0) return;
                var point = _sites[_site];
                var delta = point - ear;
                // Don't count the prop's own housing as a wall.
                bool screened = delta.magnitude > 1.7f && Physics.Raycast(ear, delta.normalized,
                    delta.magnitude - .88f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                _target = screened ? .31f : 1f;
                if (!_speaker) _speaker = studio.LocalSource(_name, _period == 0f, _radius);
                _speaker.transform.position = point;
            }

            public void Mix(StudioAudioSystem studio, float gain, float step)
            {
                if (!_speaker) return;
                _next = Mathf.Max(0f, _next - step);
                bool near = _site >= 0 && _target > 0f && gain > 0f;
                if (near && _next <= 0f && !_speaker.isPlaying)
                {
                    if (!_speaker.clip) _speaker.clip = studio.LoadSfxClip(_name);
                    if (_speaker.clip)
                    {
                        _speaker.volume = 0f;
                        PlaySource(_speaker);
                        _next = _period;
                    }
                    else _next = 4f;
                }
                _level = Mathf.MoveTowards(_level, near ? _target : 0f, step * 6f);
                _speaker.volume = _gain * gain * _level;
                if (_level == 0f && _speaker.isPlaying) _speaker.Stop();
            }
        }

        private void LeaveOffice()
        {
            _roomTick = 0f;
            _roomFloor = 0;
            if (_details != null)
                foreach (var detail in _details) detail.Clear(this);
            foreach (var key in _keystrokes) if (key) StopSource(key);
        }

        private void BindOffice(int floor)
        {
            LeaveOffice();
            _roomFloor = floor;
            _details ??= new[] { _intake, _printer, _espresso, _paper };
            var scene = SceneManager.GetActiveScene();
            if (floor == 1)
            {
                foreach (var device in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
                {
                    if (device.Kind == StationKind.ServerRack) _intake.Add(device.transform, 1.2f);
                    if (device.Kind == StationKind.CoffeeMachine) _espresso.Add(device.transform, .97f);
                    if (device.Kind == StationKind.ContractBoard) _paper.Add(device.transform, 1.07f);
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name != "Floor1_Props_And_Stations") continue;
                    var props = root.transform.Find("OfficeProps_347");
                    if (props)
                        foreach (Transform prop in props)
                            if (prop.name.EndsWith("_XeroxPhotocopier", System.StringComparison.Ordinal))
                                _printer.Add(prop, .98f);
                }
            }
            if (floor == 2)
            {
                foreach (var device in FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None))
                {
                    if (device.Kind == Floor2StationKind.ArchivePrinter) _printer.Add(device.transform, 1.13f);
                    if (device.Kind == Floor2StationKind.Espresso) _espresso.Add(device.transform, 1.12f);
                    if (device.Kind == Floor2StationKind.Intake) _paper.Add(device.transform, 1.08f);
                }
                foreach (var root in scene.GetRootGameObjects())
                    if (root.name == "Floor2_ArchitecturalOverhaul")
                        _intake.Add(root.transform.Find("Zone_06_ArchivePrintServer/Archive_ServerRack1"), 1.15f);
            }
            if (floor == 3 && Floor3Director.Instance && Floor3Director.Instance.EntryAnchor)
            {
                var props = Floor3Director.Instance.EntryAnchor.parent;
                if (props)
                {
                    _printer.Add(props.Find("DepartmentFunctionalFitout/prop_xerox_printer"), .85f);
                    foreach (Transform prop in props)
                        if (prop.name == "f3_gpu_rack") _intake.Add(prop, 1.16f);
                }
                foreach (var device in FindObjectsByType<Floor3Station>(FindObjectsSortMode.None))
                    if (device.Kind == Floor3StationKind.Coffee) _espresso.Add(device.transform, .98f);
            }
            if (floor == 4 && Floor4Director.Instance && Floor4Director.Instance.EntryAnchor)
            {
                var props = Floor4Director.Instance.EntryAnchor.parent;
                if (props)
                {
                    _printer.Add(props.Find("DepartmentFunctionalFitout/prop_xerox_printer"), .85f);
                    foreach (Transform prop in props)
                        if (prop.name == "f4_contract_lectern") _paper.Add(prop, 1.12f);
                }
                foreach (var device in FindObjectsByType<Floor4Station>(FindObjectsSortMode.None))
                {
                    if (device.Kind == Floor4StationKind.Coffee) _espresso.Add(device.transform, .98f);
                    if (device.Kind == Floor4StationKind.LeakIntake)
                        _paper.Add(device.transform, 1.04f);
                }
            }
        }

        private float OfficeGain(GameStateManager game)
        {
            if (!game || game.CurrentScreen != GameScreen.Playing || CampaignLiftTransition.IsActive ||
                game.InOutage || _currentTrack == MusicTrack.BossFight) return 0f;
            return MasterVolume * SfxVolume * _musicDuckFactor * _outsideCabin;
        }

        private void MixOffice(GameStateManager game)
        {
            if (_gameplayPaused) return;
            float gain = OfficeGain(game);
            float step = GameStateManager.UnscaledStep;
            var player = PlayerFPSController.Instance;
            if (gain > 0f && player && player.PlayerCamera)
            {
                if (_details == null || _roomFloor != game.CurrentFloor) BindOffice(game.CurrentFloor);
                _roomTick -= step;
                if (_roomTick <= 0f)
                {
                    _roomTick = .18f;
                    var ear = player.PlayerCamera.transform.position;
                    foreach (var detail in _details) detail.Locate(this, ear);
                }
            }
            if (_details != null)
                foreach (var detail in _details) detail.Mix(this, gain, step);
            foreach (var key in _keystrokes)
                if (key) UpdateOneShot(key, gain * .35f);
        }

        // Called from each posed hand. Hysteresis fires one switch per press,
        // never a stream of clicks during a held pose or an inactive desk.
        internal static void Contact(ref bool down, Vector3 position, float pressure, bool mouse)
        {
            if (pressure < .32f) down = false;
            if (down || pressure < .78f) return;
            down = true;
            var player = PlayerFPSController.Instance;
            if (!Instance || !player || (position-player.transform.position).sqrMagnitude > 42.25f) return;
            Instance.KeyDown(position, mouse);
        }

        private void KeyDown(Vector3 position, bool mouse)
        {
            float gain = OfficeGain(GameStateManager.Instance);
            if (gain <= 0f || _gameplayPaused) return;
            int slot = _strokeCursor++ & 3;
            var source = _keystrokes[slot];
            if (!source) source = _keystrokes[slot] = LocalSource("Key" + slot, false, 6.5f);
            if (source.isPlaying) return;
            int stroke = _variant++ & 15;
            int voice = mouse ? 3 : stroke is 4 or 13 ? 2 : stroke % 3 == 1 ? 1 : 0;
            if (!_switches[voice])
                _switches[voice] = LoadSfxClip(voice switch
                {
                    1 => "key_b",
                    2 => "spacebar",
                    3 => "mouse_edge",
                    _ => "key_a"
                });
            if (!_switches[voice]) return;
            source.transform.position = position;
            source.clip = _switches[voice];
            source.volume = gain * .35f;
            source.pitch = .92f + .022f * (stroke * 5 % 9);
            PlaySource(source);
        }
    }
}
