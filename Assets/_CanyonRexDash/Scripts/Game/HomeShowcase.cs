using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// The live 3D set behind the splash and home screens: Sheru on a golden podium in a marble
    /// hall, solid 3D title letters, and a carousel of miniature stage worlds. Everything is a
    /// function of time (unscaled), and the layout follows the camera's aspect ratio.
    /// It is switched off during a run. Local space: the camera looks along +Z.
    /// </summary>
    public sealed class HomeShowcase : MonoBehaviour
    {
        [Header("Sheru")]
        public Transform hero;
        public Transform body, neck, armL, armR, legL, legR, kneeL, kneeR, elbowL, elbowR, chest, ankleL, ankleR, coat;
        public Transform[] tail;
        [Header("Title")]
        public Transform title;
        public Transform[] letters;
        [Tooltip("Title width in metres at scale 1.")]
        public float titleWidth = 1f;
        [Header("Stage carousel")]
        public Transform[] worlds;
        public Transform[] flyers;
        public Transform[] locks;
        [Header("Set dressing")]
        public Transform[] coins;
        public Transform[] crowd;
        public Transform[] beams;
        public Transform passingJet;
        [Tooltip("Pool for the money show: notes, then gold bars, then coins (ShowNotes, ShowBars, rest).")]
        public Transform[] loot;
        public const int ShowNotes = 34, ShowBars = 12, ShowCoins = 18;
        [Range(20f, 60f)] public float fov = 34f;

        const float PodiumTop = 0.36f, HeroDistance = 5.8f, WorldScale = 0.066f;
        public const float CarouselX = 0.67f, CarouselY = 0.6f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        float _time, _intro = 1f, _introDuration = 1f, _home = 1f;
        bool _introPlaying;
        int _view;
        float _spin, _spinVel, _present, _cheer;
        bool[] _locked;
        Vector3 _camPos; Quaternion _camRot = Quaternion.identity; float _camFov = 34f;
        Vector3[] _crowdRest, _letterRest;
        Quaternion[] _tailRest;
        MaterialPropertyBlock _dim;
        float[] _lootBorn;
        float _twirl, _whirl, _ringBurst, _worldTurn;
        int _act, _throws;

        /// <summary>Opening sequence: Sheru walks down the carpet, the title drops in, then the view settles on the menu.</summary>
        public void PlayIntro(float seconds)
        {
            _introDuration = Mathf.Max(0.5f, seconds);
            _intro = 0f; _home = 0f; _introPlaying = true;
        }

        public void EndIntro(bool instant)
        {
            _intro = 1f; _introPlaying = false;
            if (instant) _home = 1f;
        }

        public void SetLocks(bool[] locked)
        {
            _locked = locked;
            _dim ??= new MaterialPropertyBlock();
            for (int i = 0; i < worlds.Length; i++)
            {
                bool off = locked != null && i < locked.Length && locked[i];
                if (i < locks.Length && locks[i]) locks[i].gameObject.SetActive(off);
                _dim.SetColor(BaseColorId, off ? new Color(0.3f, 0.3f, 0.42f) : Color.white);
                foreach (var r in worlds[i].GetComponentsInChildren<Renderer>(true))
                    if (!locks[i] || !r.transform.IsChildOf(locks[i])) r.SetPropertyBlock(off ? _dim : null);
            }
        }

        /// <summary>Turns the carousel to a stage (the short way round); Sheru presents it.</summary>
        public void View(int index, bool instant = false)
        {
            if (index != _view) _present = 1f;
            _view = index;
            if (!instant) return;
            _spin = index; _spinVel = 0f; _present = 0f;
        }

        public void Cheer() => _cheer = 1f;

        /// <summary>One tap of the money show: 0 = notes fly, 1 = gold bars, 2 = he twirls in a burst of coins. Returns which.</summary>
        public int MoneyShow()
        {
            int act = _act; _act = (_act + 1) % 3; _throws++;
            _lootBorn ??= NewLoot();
            _cheer = 1f; _ringBurst = 1f;
            if (act == 2) _twirl = 1f;
            for (int i = 0; i < loot.Length; i++)
            {
                int kind = i < ShowNotes ? 0 : i < ShowNotes + ShowBars ? 1 : 2;
                bool join = kind == act || (kind == 0 && i % 3 == _throws % 3); // some notes fly every time
                if (join) _lootBorn[i] = _time + Hash(i, 7) * (act == 0 ? 0.7f : 0.25f);
            }
            return act;
        }

        /// <summary>Full turn of the stage model in front.</summary>
        public void SpinWorld() => _worldTurn = 1f;

        float[] NewLoot() { var b = new float[loot.Length]; for (int i = 0; i < b.Length; i++) b[i] = -99f; return b; }
        float Hash(int i, int salt) => Mathf.Repeat(Mathf.Sin(i * 12.99f + salt * 78.23f + _throws * 3.7f) * 43758.55f, 1f);

        void PoseLoot(float t)
        {
            _lootBorn ??= NewLoot();
            for (int i = 0; i < loot.Length; i++)
            {
                const float life = 3f;
                float a = t - _lootBorn[i]; bool on = a > 0f && a < life;
                if (loot[i].gameObject.activeSelf != on) loot[i].gameObject.SetActive(on);
                if (!on) continue;
                // Seeds are fixed per item, so a later tap cannot make flying items jump.
                float r1 = Mathf.Repeat(i * 0.618f, 1f), r2 = Mathf.Repeat(i * 0.414f + 0.3f, 1f), r3 = Mathf.Repeat(i * 0.732f + 0.6f, 1f);
                bool note = i < ShowNotes;
                float vx = Mathf.Lerp(-1.7f, 3.4f, r1), vy = Mathf.Lerp(2.6f, 4.8f, r2), vz = Mathf.Lerp(-2.2f, 0.4f, r3);
                float drag = note ? 1.5f : 0.5f, glide = (1f - Mathf.Exp(-drag * a)) / drag;
                float fall = note ? 0.85f * Mathf.Max(0f, a - 0.35f) : 2.6f * a * a; // notes float down, metal drops
                var from = new Vector3(i % 2 == 0 ? 0.42f : -0.42f, 1.55f, -0.2f) * MenuSize;
                var p = from + new Vector3(vx * glide, vy * glide - fall, vz * glide);
                if (note) p += new Vector3(Mathf.Sin(a * 3.2f + i) * 0.14f, Mathf.Sin(a * 6.4f + i) * 0.04f, 0f) * Mathf.Clamp01(a);
                loot[i].localPosition = p;
                loot[i].localRotation = note ? Quaternion.Euler(a * 150f + i * 47f, Mathf.Sin(a * 2.6f + i) * 60f, a * 70f + i * 31f) : Quaternion.Euler(a * 210f + i * 60f, a * 260f + i * 35f, 0f);
                loot[i].localScale = Vector3.one * (note ? 0.92f : i < ShowNotes + ShowBars ? 0.42f : 0.46f) * S(0f, 0.12f, a) * (1f - S(life - 0.45f, life, a));
            }
        }

        public void GetCamera(out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            position = transform.TransformPoint(_camPos);
            rotation = transform.rotation * _camRot;
            fieldOfView = _camFov;
        }

        /// <summary>Advance and pose everything. Called by the camera rig, so the view and the set never disagree.</summary>
        public void Tick(float dt, float aspect)
        {
            Capture();
            dt = Mathf.Min(dt, 0.05f);
            _time += dt;
            if (_introPlaying)
            {
                _intro += dt / _introDuration;
                if (_intro >= 1f) EndIntro(false);
            }
            else _home = Mathf.MoveTowards(_home, 1f, dt / 1f);
            _present = Mathf.MoveTowards(_present, 0f, dt / 1.7f);
            _cheer = Mathf.MoveTowards(_cheer, 0f, dt / 1.2f);
            _twirl = Mathf.MoveTowards(_twirl, 0f, dt / 0.9f);
            _worldTurn = Mathf.MoveTowards(_worldTurn, 0f, dt / 1.1f);
            _ringBurst = Mathf.MoveTowards(_ringBurst, 0f, dt / 1.6f);
            _whirl += _ringBurst * _ringBurst * 7f * dt;
            int n = Mathf.Max(1, worlds.Length);
            float target = _spin + Mathf.DeltaAngle(_spin * 360f / n, _view * 360f / n) * n / 360f;
            _spin = Mathf.SmoothDamp(_spin, target, ref _spinVel, 0.22f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
            Pose(aspect);
        }

        const float MenuSize = 1.4f; // how much bigger Sheru stands on the menu than in the intro

        void Capture()
        {
            if (_crowdRest != null) return;
            _crowdRest = System.Array.ConvertAll(crowd, t => t.localPosition);
            _letterRest = System.Array.ConvertAll(letters, t => t.localPosition);
            _tailRest = System.Array.ConvertAll(tail, t => t.localRotation);
        }

        static float S(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float Bounce(float k)
        {
            const float n = 7.5625f, d = 2.75f;
            if (k < 1f / d) return n * k * k;
            if (k < 2f / d) { k -= 1.5f / d; return n * k * k + 0.75f; }
            if (k < 2.5f / d) { k -= 2.25f / d; return n * k * k + 0.9375f; }
            k -= 2.625f / d; return n * k * k + 0.984375f;
        }

        void Pose(float aspect)
        {
            float t = _time, u = _intro, h = S(0f, 1f, _home);
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

            // ---- Sheru
            float walk = 1f - S(0.44f, 0.52f, u);
            float z = Mathf.Lerp(8.5f, 0f, Mathf.Clamp01(u / 0.5f));
            float ground = PodiumTop * S(1.7f, 0.9f, z);
            float cheer = Mathf.Max(S(0.52f, 0.6f, u) * (1f - S(0.84f, 0.92f, u)), S(0f, 0.25f, _cheer));
            float twirl = S(0f, 1f, 1f - _twirl); // hop and full turn
            hero.localPosition = new Vector3(0f, ground + Mathf.Sin(Mathf.Clamp01(_twirl) * Mathf.PI) * 0.22f, z);
            hero.localRotation = Quaternion.Euler(0f, 90f - 9f * h - 14f * S(0f, 0.5f, _present) + 360f * twirl, 0f); // turns slightly to the stages
            float big = Mathf.Lerp(1f, MenuSize, h);
            hero.localScale = Vector3.one * big;
            PoseHero(t, walk, cheer, h);

            // ---- camera
            float halfW = tan * HeroDistance * aspect;
            var chase = new Vector3(0.75f, Mathf.Lerp(0.45f, 1.25f, S(0f, 0.4f, u)), z - Mathf.Lerp(1.9f, 4.4f, S(0f, 0.45f, u)));
            var chaseLook = new Vector3(0f, Mathf.Lerp(0.5f, 1.35f, S(0f, 0.3f, u)), z);
            var wide = new Vector3(Mathf.Sin(t * 0.5f) * 0.08f, 1.62f, -7.3f);
            var wideLook = new Vector3(0f, 1.85f, 0f);
            float w = S(0.42f, 0.62f, u);
            var pos = Vector3.Lerp(chase, wide, w); var look = Vector3.Lerp(chaseLook, wideLook, w);
            var menu = new Vector3(halfW * 0.52f + Mathf.Sin(t * 0.32f) * 0.07f, 1.66f + Mathf.Sin(t * 0.45f) * 0.03f, -HeroDistance);
            var menuLook = new Vector3(halfW * 0.52f, 1.66f, 0f);
            pos = Vector3.Lerp(pos, menu, h); look = Vector3.Lerp(look, menuLook, h);
            _camPos = pos; _camRot = Quaternion.LookRotation(look - pos, Vector3.up); _camFov = fov;

            Vector3 At(float vx, float vy, float dist) =>
                _camPos + _camRot * new Vector3((vx * 2f - 1f) * tan * dist * aspect, (vy * 2f - 1f) * tan * dist, dist);

            // ---- title: drops in letter by letter, then shrinks to the corner
            float full = 2f * tan * 5f * aspect;
            title.localPosition = At(Mathf.Lerp(0.5f, 0.225f, h), Mathf.Lerp(0.76f, 0.885f, h), 5f);
            title.localRotation = _camRot * Quaternion.Euler(-6f, Mathf.Lerp(0f, 5f, h) + Mathf.Sin(t * 0.8f) * 3f, 0f);
            // Limited by the width on squarer screens and by the height on long phones (the two lines are ~2 m tall).
            float byHeight = 2f * tan * 5f / 2f;
            title.localScale = Vector3.one * Mathf.Lerp(Mathf.Min(0.58f * full / titleWidth, 0.37f * byHeight), Mathf.Min(0.36f * full / titleWidth, 0.165f * byHeight), h);
            for (int i = 0; i < letters.Length; i++)
            {
                float k = Mathf.Clamp01((u - 0.52f - i * 0.014f) / 0.17f);
                float wave = Mathf.Max(0f, Mathf.Sin(t * 1.6f - i * 0.45f) - 0.75f) * 4f; // a ripple runs through the letters
                letters[i].gameObject.SetActive(k > 0f);
                letters[i].localPosition = _letterRest[i] + new Vector3(0f, (1f - Bounce(k)) * 1.6f * titleWidth * 0.4f + wave * 0.012f * titleWidth, 0f);
                letters[i].localRotation = Quaternion.Euler((1f - k) * -70f, wave * 16f, 0f);
            }

            // ---- stage worlds
            float fit = Mathf.Min(1f, aspect / 1.6f);
            var centre = At(CarouselX, CarouselY, 5.2f);
            int n = worlds.Length;
            for (int i = 0; i < n; i++)
            {
                float a = (i - _spin) * Mathf.PI * 2f / n, front = Mathf.Cos(a) * 0.5f + 0.5f;
                float size = WorldScale * fit * Mathf.Lerp(0.42f, 1f, front) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_home * 1.8f - 0.6f - i * 0.08f));
                worlds[i].gameObject.SetActive(size > 0.0005f);
                if (size <= 0.0005f) continue;
                worlds[i].localPosition = centre + new Vector3(Mathf.Sin(a) * 1.75f * fit, Mathf.Sin(t * 1.3f + i * 2f) * 0.03f - 0.22f * front, (1f - front) * 2.4f);
                worlds[i].localRotation = Quaternion.Euler(-24f, Mathf.Sin(t * 0.5f + i) * 16f + Mathf.Clamp(_spinVel, -3f, 3f) * 14f + (i == _view ? 360f * S(0f, 1f, 1f - _worldTurn) : 0f), 0f);
                worlds[i].localScale = Vector3.one * size * (i == _view ? 1f + 0.12f * Mathf.Sin(_worldTurn * Mathf.PI) : 1f);
                if (i < flyers.Length && flyers[i])
                {
                    float b = t * 0.9f + i * 2f;
                    flyers[i].localPosition = new Vector3(Mathf.Sin(b) * 12.5f, 11.5f + Mathf.Sin(b * 2f) * 0.8f, -Mathf.Cos(b) * 9f);
                    flyers[i].localRotation = Quaternion.Euler(0f, Mathf.Atan2(-Mathf.Sin(b) * 9f, Mathf.Cos(b) * 12.5f) * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-14f, 0f, 0f);
                }
                if (i < locks.Length && locks[i])
                    locks[i].localRotation = Quaternion.Euler(24f, 0f, Mathf.Sin(t * 2.2f) * 7f);
            }

            PoseLoot(t);

            // ---- coins circle the podium after the title lands
            float ring = S(0.62f, 0.8f, u);
            for (int i = 0; i < coins.Length; i++)
            {
                float a = t * 0.7f + _whirl + i * Mathf.PI * 2f / coins.Length;
                coins[i].gameObject.SetActive(ring > 0.01f);
                coins[i].localPosition = new Vector3(Mathf.Cos(a) * 1.15f * Mathf.Lerp(1f, 1.2f, h) * ring * (1f + 0.35f * _ringBurst), 0.62f + Mathf.Sin(a * 2f + t) * 0.16f + (1f - ring) * 1.5f, Mathf.Sin(a) * 1.0f * ring);
                coins[i].localRotation = Quaternion.Euler(0f, t * 150f + i * 40f, 0f);
                coins[i].localScale = Vector3.one * 0.42f * ring;
            }

            for (int i = 0; i < crowd.Length; i++)
            {
                crowd[i].localPosition = _crowdRest[i] + new Vector3(Mathf.Sign(_crowdRest[i].x) * 14f * h, 0f, 0f); // the bodyguards step aside for the menu
                crowd[i].localRotation = Quaternion.Euler(0f, 90f + Mathf.Sign(_crowdRest[i].x) * 38f + Mathf.Sin(t * 0.7f + i * 2.1f) * 2f, 0f);
            }
            for (int i = 0; i < beams.Length; i++)
                beams[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * (14f + Mathf.Sin(t * 0.7f + i * 1.3f) * 16f));
            if (passingJet)
            {
                float j = Mathf.Repeat(t / 15f + 0.35f, 1f);
                passingJet.localPosition = new Vector3(Mathf.Lerp(-24f, 24f, j), 5f + j * 4f, 24f);
                passingJet.localRotation = Quaternion.Euler(0f, 0f, 9f);
            }
        }

        void PoseHero(float t, float walk, float cheer, float home)
        {
            float cycle = t * 0.95f, g = cycle * Mathf.PI * 2f, s = -Mathf.Cos(g + 0.25f), c = Mathf.Cos(g); // s: +1 = right arm forward
            float breathe = Mathf.Sin(t * 1.7f), stand = 1f - walk;
            float shift = Mathf.Sin(t * 0.55f) * stand; // his weight drifts from one leg to the other
            float present = S(0f, 0.3f, _present) * (1f - cheer);

            var l = HumanGait.Lerp(new HumanGait.Leg { hip = 2f + shift * 1.5f, knee = 5f + shift * 3f, ankle = 3f + shift * 1.5f }, HumanGait.Walk(cycle), walk);
            var r = HumanGait.Lerp(new HumanGait.Leg { hip = 1.5f - shift * 1.5f, knee = 4f - shift * 3f, ankle = 2.5f - shift * 1.5f }, HumanGait.Walk(cycle + 0.5f), walk);
            float hips = -6f * Mathf.Cos(g + 0.4f) * walk, sway = Mathf.Sin(g + 0.6f) * walk, lean = -2.5f * walk;
            body.localPosition = new Vector3(0f, 0.68f + HumanGait.Ground(l, r, lean), sway * 0.018f + shift * 0.012f);
            body.localRotation = Quaternion.Euler(sway * 2f + shift * 1.2f, hips, lean);
            legL.localRotation = Quaternion.Euler(-shift * 1.2f, -hips, l.hip); legR.localRotation = Quaternion.Euler(-shift * 1.2f, -hips, r.hip);
            kneeL.localRotation = Quaternion.Euler(0f, 0f, -l.knee); kneeR.localRotation = Quaternion.Euler(0f, 0f, -r.knee);
            if (chest)
            {
                chest.localRotation = Quaternion.Euler(-sway * 2.6f - shift * 1.8f, 11f * Mathf.Cos(g + 0.2f) * walk + shift * 2f, breathe * 0.7f - 1f * walk);
                ankleL.localRotation = Quaternion.Euler(0f, 0f, l.ankle); ankleR.localRotation = Quaternion.Euler(0f, 0f, r.ankle);
            }

            var armRest = Quaternion.Euler(0f, 0f, 1f + breathe * 0.7f + s * 20f * walk);
            // Arms hang relaxed; they only go up when he cheers.
            var up = Quaternion.Euler(-34f, 0f, 22f);
            armR.localRotation = Quaternion.Slerp(armRest, up, cheer);
            armL.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 0f, 1f + breathe * 0.7f - s * 20f * walk), Quaternion.Euler(34f, 0f, 22f), cheer * 0.9f);
            if (elbowR)
            {
                var bent = Quaternion.Euler(0f, 0f, 14f + (10f - 9f * Mathf.Cos(g)) * walk);
                var bentR = Quaternion.Euler(0f, 0f, 14f + (10f + 9f * Mathf.Cos(g)) * walk);
                var greet = Quaternion.Euler(-88f + Mathf.Sin(t * 7f) * 13f, 0f, 14f);
                elbowR.localRotation = Quaternion.Slerp(bentR, greet, cheer);
                elbowL.localRotation = Quaternion.Slerp(bent, Quaternion.Euler(88f, 0f, 14f), cheer * 0.9f);
            }

            neck.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 4f, Mathf.Sin(t * 0.6f) * 9f * (1f - walk) - 5f * Mathf.Cos(g + 0.2f) * walk + present * 22f, breathe * 0.8f + cheer * 4f);
            for (int i = 0; i < tail.Length; i++)
                tail[i].localRotation = _tailRest[i] * Quaternion.Euler(0f, Mathf.Sin(t * 2.4f - i * 0.6f) * 13f, Mathf.Sin(t * 1.7f - i * 0.5f) * 5f);
            if (coat) coat.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Abs(c) * 9f * walk);
        }
    }
}
