using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>When Sheru says something.</summary>
    public enum VoiceCue { Welcome, Tap, Stage1, Stage2, Stage3, Milestone, Treasure, NearMiss, Hit, GameOver, Record, Pause }

    [System.Serializable]
    public struct VoiceLine
    {
        public VoiceCue cue;
        public string text;
        public AudioClip clip;
    }

    /// <summary>One tune in three layers of equal length: calm groove, beats, full band.</summary>
    [System.Serializable]
    public struct MusicLayers { public AudioClip groove, beat, full; }

    /// <summary>
    /// Music that follows the run (home theme and per-stage tune with crossfade; beats and melody join in as the energy rises) and pooled one-shot SFX. Listens to gameplay events
    /// itself, so gameplay code never references audio. Sheru's spoken lines dip the music. Music / SFX toggles persist in SaveData.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public GameManager game;
        public RexController rex;
        [Range(0f, 1f)] public float musicVolume = 0.12f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        [Range(0f, 1f)] public float voiceVolume = 1f;

        [Header("Clips")]
        public AudioClip jump, land, coin, gem, hit, milestone, record, click, whoosh, gameOver, homeMusic;
        [Header("Power-ups")]
        public PowerUpController powerUps;
        public GunWeapon gun;
        public AudioClip powerUp, powerDown, shot, shatter, smash;
        [Tooltip("An obstacle blows up around him (star). One of these at a time, never the same twice in a row.")]
        public AudioClip[] blasts;
        [Tooltip("An obstacle is shot to pieces (gun).")]
        public AudioClip[] breaks;
        [Tooltip("The gun fires.")]
        public AudioClip[] gunshots;
        int _blast, _break, _gunshot;
        [Tooltip("The extra layers of each tune, found by its groove clip.")]
        public MusicLayers[] layers;
        public VoiceLine[] voices;

        /// <summary>A line starts (text, seconds) – the UI shows it.</summary>
        public event System.Action<string, float> Spoke;

        /// <summary>Plays the three layers of one tune in step.</summary>
        sealed class Deck
        {
            public AudioClip clip;
            readonly AudioSource[] _s; readonly AudioLowPassFilter[] _f;
            public Deck(AudioSource[] sources)
            {
                _s = sources;
                _f = System.Array.ConvertAll(sources, s => s.gameObject.AddComponent<AudioLowPassFilter>());
            }
            public void Play(MusicLayers m)
            {
                clip = m.groove; double at = AudioSettings.dspTime + 0.08;
                for (int i = 0; i < 3; i++)
                {
                    _s[i].Stop(); _s[i].clip = i == 0 ? m.groove : i == 1 ? m.beat : m.full; _s[i].volume = 0f;
                    if (_s[i].clip) _s[i].PlayScheduled(at);
                }
            }
            public void Set(float volume, float beat, float full, float cutoff)
            {
                for (int i = 0; i < 3; i++)
                {
                    _s[i].volume = volume * (i == 0 ? 1f : i == 1 ? beat : full);
                    _f[i].enabled = cutoff < 18000f; _f[i].cutoffFrequency = cutoff;
                }
            }
            public void Stop() { if (!clip) return; clip = null; foreach (var s in _s) s.Stop(); }
        }

        Deck _musicA, _musicB, _activeMusic;
        float _energy, _boost, _beat, _full, _open = 1f;
        AudioSource[] _sfx;
        AudioSource _voice, _voiceBefore;
        AudioClip _stageMusic;
        readonly int[] _turn = new int[System.Enum.GetValues(typeof(VoiceCue)).Length];
        float _voiceEnd, _sayAt = -1f;
        VoiceCue _sayCue;
        int _runs;
        int _next;
        float _fade = 1f;
        float _duck = 1f;

        public bool MusicOn
        {
            get => SaveData.MusicOn;
            set { SaveData.MusicOn = value; SaveData.Save(); }
        }

        public bool SfxOn
        {
            get => SaveData.SfxOn;
            set { SaveData.SfxOn = value; SaveData.Save(); }
        }

        public bool VoiceOn
        {
            get => SaveData.VoiceOn;
            set { SaveData.VoiceOn = value; SaveData.Save(); if (!value) CutVoice(); }
        }

        void Awake()
        {
            Instance = this;
            _voice = NewSource("Voice", false);
            _voiceBefore = NewSource("Voice2", false);
            for (int i = 0; i < _turn.Length; i++) _turn[i] = Random.Range(0, 100);
            _musicA = NewDeck("MusicA");
            _musicB = NewDeck("MusicB");
            _activeMusic = _musicA;
            _sfx = new AudioSource[6];
            for (int i = 0; i < _sfx.Length; i++) _sfx[i] = NewSource("Sfx" + i, false);
        }

        Deck NewDeck(string name) => new Deck(new[] { NewSource(name + "_Groove", true), NewSource(name + "_Beat", true), NewSource(name + "_Full", true) });

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            return s;
        }

        void OnEnable()
        {
            if (rex) { rex.Jumped += OnJump; rex.Landed += OnLand; }
            if (game)
            {
                game.ItemCollected += OnCollected;
                if (powerUps) { powerUps.Activated += OnPowerUp; powerUps.Expired += OnPowerDown; powerUps.BoardBroken += OnBoardBroken; powerUps.ObstacleBlasted += OnBlast; }
                if (gun) { gun.Fired += OnShot; gun.Destroyed += OnShatter; }
                game.RexHit += OnHit;
                game.MilestoneReached += OnMilestone;
                game.NewRecord += OnRecord;
                game.RunEnded += OnRunEnded;
                game.StateChanged += OnState;
                game.NearMiss += OnNearMiss;
            }
        }

        void OnDisable()
        {
            if (rex) { rex.Jumped -= OnJump; rex.Landed -= OnLand; }
            if (game)
            {
                game.ItemCollected -= OnCollected;
                if (powerUps) { powerUps.Activated -= OnPowerUp; powerUps.Expired -= OnPowerDown; powerUps.BoardBroken -= OnBoardBroken; powerUps.ObstacleBlasted -= OnBlast; }
                if (gun) { gun.Fired -= OnShot; gun.Destroyed -= OnShatter; }
                game.RexHit -= OnHit;
                game.MilestoneReached -= OnMilestone;
                game.NewRecord -= OnRecord;
                game.RunEnded -= OnRunEnded;
                game.StateChanged -= OnState;
                game.NearMiss -= OnNearMiss;
            }
            if (Instance == this) Instance = null;
        }

        public void PlayMusic(AudioClip clip)
        {
            if (!clip || _activeMusic.clip == clip) return;
            var next = _activeMusic == _musicA ? _musicB : _musicA;
            var set = new MusicLayers { groove = clip };
            if (layers != null) foreach (var l in layers) if (l.groove == clip) set = l;
            next.Play(set);
            _activeMusic = next;
            _fade = 0f;
        }

        public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (!clip || !SfxOn) return;
            var s = _sfx[_next];
            _next = (_next + 1) % _sfx.Length;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume * sfxVolume);
        }

        /// <summary>The selected stage's loop: heard while running, the home theme plays in the menu.</summary>
        public void SetStageMusic(AudioClip clip)
        {
            _stageMusic = clip;
            PlayMusic(game && game.State != GameState.Home || !homeMusic ? clip : homeMusic);
        }

        /// <summary>Sheru says the next line of a cue. Unless <paramref name="interrupt"/>, he first finishes what he is saying and then stays quiet for <paramref name="rest"/> seconds.</summary>
        public void Say(VoiceCue cue, bool interrupt = false, float rest = 0f)
        {
            if (!VoiceOn || voices == null || (!interrupt && Time.unscaledTime < _voiceEnd + rest)) return;
            int count = 0;
            foreach (var v in voices) if (v.cue == cue) count++;
            if (count == 0) return;
            int pick = _turn[(int)cue]++ % count;
            foreach (var v in voices)
            {
                if (v.cue != cue || pick-- > 0) continue;
                CutVoice();
                _voice.clip = v.clip;
                _voice.volume = voiceVolume;
                FrameWatch.Mark("voice");
                _voice.Play();
                float seconds = v.clip ? v.clip.length : 1.5f;
                _voiceEnd = Time.unscaledTime + seconds;
                Spoke?.Invoke(v.text, seconds);
                return;
            }
        }

        float _sfxDuck = 1f;
        VoiceCue _afterFall;
        bool _afterFallDue;

        /// <summary>He stops talking: faded out within a few hundredths of a second, because a hard cut clicks.</summary>
        void CutVoice()
        {
            if (!_voice.isPlaying) return;
            _voiceBefore.Stop();
            (_voice, _voiceBefore) = (_voiceBefore, _voice);
        }

        void SayLater(VoiceCue cue, float delay) { _sayCue = cue; _sayAt = Time.unscaledTime + delay; }

        /// <summary>Something exciting happened: the band plays up for a few seconds.</summary>
        public void Lift(float amount) => _boost = Mathf.Min(1f, _boost + amount);

        /// <summary>How much of the band plays: grows with the speed of the run, coins, stunts and taps push it further.</summary>
        void MixMusic(float dt)
        {
            _boost = Mathf.MoveTowards(_boost, 0f, dt / 7f);
            var state = game ? game.State : GameState.Home;
            bool crashed = state == GameState.GameOver || (rex && rex.IsDefeated && state != GameState.Home);
            float want = 0.1f;
            if (state == GameState.Playing || state == GameState.Paused)
                want = 0.22f + 0.95f * Mathf.InverseLerp(game.difficulty.startSpeed, Mathf.Lerp(game.difficulty.startSpeed, game.difficulty.maxSpeed, 0.62f), game.scroller.Speed);
            want = crashed ? 0f : Mathf.Clamp01(want + _boost);
            if (crashed) _boost = 0f;
            _energy = Mathf.MoveTowards(_energy, want, dt * (crashed ? 3f : want > _energy ? 0.8f : 0.35f));
            _beat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.4f, _energy));
            _full = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.8f, _energy));
            // Paused or knocked down: the music sounds as if from the next room.
            _open = Mathf.MoveTowards(_open, crashed || state == GameState.Paused ? 0f : 1f, dt * 3f);
        }

        public void Click() => Play(click, 0.8f);
        public void Whoosh() => Play(whoosh, 0.6f);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, dt / 0.8f);
            float target = game && game.State == GameState.Paused ? 0.35f : game && game.State == GameState.GameOver ? 0.6f : 1f;
            if (_voiceBefore.isPlaying)
            {
                _voiceBefore.volume = Mathf.MoveTowards(_voiceBefore.volume, 0f, dt / 0.07f);
                if (_voiceBefore.volume <= 0f) _voiceBefore.Stop();
            }
            if (_voice.isPlaying) target *= 0.03f; // his words always come first
            // Effects step back too, also the ones that are already sounding.
            _sfxDuck = Mathf.MoveTowards(_sfxDuck, _voice.isPlaying ? 0.16f : 1f, dt * (_voice.isPlaying ? 10f : 2.5f));
            foreach (var s in _sfx) s.volume = _sfxDuck;
            // A line that is waiting lets him finish the one he is saying.
            if (_sayAt >= 0f && Time.unscaledTime >= Mathf.Max(_sayAt, _voice.isPlaying ? _voiceEnd + 0.15f : 0f)) { _sayAt = -1f; Say(_sayCue, true); if (_afterFallDue) { _afterFallDue = false; SayLater(_afterFall, 0.5f); } }
            else if (_sayAt < 0f && _afterFallDue) { _afterFallDue = false; SayLater(_afterFall, 0.5f); }
            _duck = Mathf.MoveTowards(_duck, target, dt * (target < _duck ? 12f : 1.5f));
            float v = MusicOn ? musicVolume * _duck : 0f;
            var other = _activeMusic == _musicA ? _musicB : _musicA;
            MixMusic(dt);
            float cutoff = 700f * Mathf.Pow(22000f / 700f, _open);
            _activeMusic.Set(v * _fade, _beat, _full, cutoff);
            other.Set(v * (1f - _fade), _beat, _full, cutoff);
            if (_fade >= 1f) other.Stop();
        }

        void OnJump() => Play(jump, 0.55f, Random.Range(0.96f, 1.05f) * (rex && rex.Height > 0.6f ? 1.25f : 1f)); // brighter for the second jump
        void OnLand(float impact) { if (impact > 0.25f) Play(land, 0.35f + 0.4f * impact); }
        void OnCollected(TrackObject o)
        {
            if (TrackCatalog.IsPowerUp(o.kind)) return; // OnPowerUp
            int worth = TrackCatalog.CoinWorth(o.kind);
            Lift(worth >= 3 ? 0.3f : 0.04f);
            if (worth >= 10) Say(VoiceCue.Treasure, false, 3f);
            if (worth >= 3) Play(gem, 0.8f, worth >= 10 ? 1.2f : worth == 3 ? 0.9f : 1f);
            else if (worth == 2) Play(coin, 0.65f, 0.8f);
            else Play(coin, 0.55f, Random.Range(0.98f, 1.04f));
        }
        void OnPowerUp(PowerUpDefinition d) { Lift(0.5f); Play(powerUp, 0.8f, d.id == PowerUpId.Star ? 1f : d.id == PowerUpId.Gun ? 0.9f : d.id == PowerUpId.Magnet ? 1.12f : 0.82f); }
        void OnBoardBroken(TrackObject o) { Play(smash ? smash : hit, 1f); Play(shatter, 0.8f, 0.8f); }
        void OnBlast(TrackObject o) { Lift(0.25f); Play(Another(blasts, ref _blast, smash), 1f / Mathf.Max(0.5f, sfxVolume), Random.Range(0.92f, 1f)); }

        static AudioClip Another(AudioClip[] set, ref int last, AudioClip otherwise)
        {
            if (set == null || set.Length == 0) return otherwise;
            last = (last + Random.Range(1, Mathf.Max(2, set.Length))) % set.Length;
            return set[last];
        }

        void OnPowerDown(PowerUpDefinition d) => Play(powerDown, 0.55f);
        void OnShot() => Play(Another(gunshots, ref _gunshot, shot), 0.65f, Random.Range(0.96f, 1.05f));
        void OnShatter(TrackObject o) { Lift(0.15f); Play(Another(breaks, ref _break, shatter), 0.75f, Random.Range(0.94f, 1.08f)); }
        void OnHit() { Play(hit, 1f); CutVoice(); SayLater(VoiceCue.Hit, 0.3f); }
        void OnNearMiss() { Lift(0.2f); if (Random.value < 0.4f) Say(VoiceCue.NearMiss, false, 5f); }
        void OnMilestone(int metres) { Lift(0.4f); Play(milestone, 0.7f); Say(VoiceCue.Milestone, false, 1f); }
        void OnRecord() { Lift(0.6f); Play(record, 0.8f); }
        void OnRunEnded(int score, bool best) { Play(best ? record : gameOver, 0.75f); _afterFall = best ? VoiceCue.Record : VoiceCue.GameOver; _afterFallDue = true; }
        void OnState(GameState s)
        {
            if (s != GameState.GameOver) { _sayAt = -1f; _afterFallDue = false; }
            if (s == GameState.Home) { CutVoice(); _voiceEnd = 0f; if (homeMusic) PlayMusic(homeMusic); }
            else if (s == GameState.Paused) Say(VoiceCue.Pause, true);
            else if (s == GameState.Playing && game.RunCount != _runs) // a new run, not a resume
            {
                _runs = game.RunCount;
                PlayMusic(_stageMusic);
                Say((VoiceCue)((int)VoiceCue.Stage1 + Mathf.Clamp(game.CurrentStageIndex, 0, 2)), true);
            }
        }
    }
}
