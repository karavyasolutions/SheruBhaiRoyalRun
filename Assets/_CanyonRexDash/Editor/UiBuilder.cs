using System;
using System.Collections.Generic;
using System.IO;
using CanyonRexDash.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Generates the UI art: TextMeshPro essentials (imported from the ugui package once), the
    /// Yatra One SDF font asset and its outline / logo materials, rounded panel sprites, a
    /// procedural (SDF-rasterised) icon set, the rendered rex emblem, stage thumbnails rendered
    /// from the real scenery, and the app icon (default + Android adaptive layers).
    /// Everything is original and generated here; the font is SIL OFL.
    /// </summary>
    public static class UiBuilder
    {
        const string Root = "Assets/_CanyonRexDash";
        const string UiDir = Root + "/Art/UI";
        const string IconDir = UiDir + "/Icons";
        const string FontPath = Root + "/Art/Fonts/YatraOne-Regular.ttf";
        const string FontAssetPath = UiDir + "/YatraOne SDF.asset";
        public const string SkinPath = UiDir + "/UiSkin.asset";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        const int RenderLayer = 31;

        // ================================================================== skin (font, sprites, icons)

        public static UiSkin BuildSkin()
        {
            EnsureFolder(UiDir);
            EnsureFolder(IconDir);
            EnsureTmpEssentials();

            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinPath);
            if (!skin)
            {
                skin = ScriptableObject.CreateInstance<UiSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }

            skin.font = EnsureFontAsset(FontPath, FontAssetPath, "YatraOne SDF");
            skin.modern = skin.font;
            skin.modernSoft = FontMaterial("Yatra Soft", skin.modern, 0f, 0.02f, true);
            skin.modernSoft.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            skin.modernSoft.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.25f);
            skin.modernSoft.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.25f);
            skin.modernSoft.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.7f);
            skin.modernSoft.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.03f, 0.1f, 0.75f));
            EditorUtility.SetDirty(skin.modernSoft);
            skin.outlined = FontMaterial("Yatra Outlined", skin.font, 0.2f, 0.06f, false);
            skin.logo = FontMaterial("Yatra Logo", skin.font, 0.28f, 0.14f, true);

            skin.round = ShapeSprite("Round", 128, 128, p => RoundBox(p, new Vector2(64, 64), new Vector2(64, 64), 40f), 48);
            skin.roundRing = ShapeSprite("RoundRing", 128, 128, p => Mathf.Abs(RoundBox(p, new Vector2(64, 64), new Vector2(59, 59), 38f)) - 5f, 48);
            skin.hairline = ShapeSprite("Hairline", 128, 128, p => Mathf.Abs(RoundBox(p, new Vector2(64, 64), new Vector2(62, 62), 38f)) - 1.6f, 48);
            skin.chevron = ShapeSprite("Chevron", 128, 128, p =>
            {
                var q = new Vector2(p.x, 64f + Mathf.Abs(p.y - 64f)); Vector2 a = new Vector2(82f, 64f), ab = new Vector2(-34f, 34f);
                return (q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude)).magnitude - 7f;
            }, 0);
            skin.pill = ShapeSprite("Pill", 132, 128, p => RoundBox(p, new Vector2(66, 64), new Vector2(66, 64), 64f), 64);
            skin.circle = ShapeSprite("Circle", 256, 256, p => Circle(p, new Vector2(128, 128), 127f), 0);
            skin.glow = WriteSprite("Glow", 256, 256, (x, y) =>
            {
                float d = Mathf.Clamp01(new Vector2(x - 128f, y - 128f).magnitude / 128f);
                float a = (1f - d) * (1f - d);
                return new Color(1f, 1f, 1f, a);
            }, 0);
            skin.gradient = WriteSprite("Gradient", 8, 128, (x, y) =>
            {
                float t = y / 127f; // 0 bottom → 1 top
                return new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t));
            }, 0);

            BuildBossFrame(skin);
            BuildIcons(skin);
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            return skin;
        }

        /// <summary>Popup art: stepped art-deco gold frame, pinstripe cloth, engraved plate, banknotes and coin stacks.</summary>
        static void BuildBossFrame(UiSkin s)
        {
            var c = new Vector2(96f, 96f);
            Vector2 Corner(Vector2 p) => new Vector2(96f - Mathf.Abs(p.x - 96f), 96f - Mathf.Abs(p.y - 96f)); // distance to the nearest corner's edges
            float Panel(Vector2 p)
            {
                var q = Corner(p); // two square steps cut from every corner
                float cut = Mathf.Min(Mathf.Max(q.x - 18f, q.y - 42f), Mathf.Max(q.x - 42f, q.y - 18f));
                return Mathf.Max(RoundBox(p, c, new Vector2(94f, 94f), 0f), -cut);
            }
            s.plaque = ShapeSprite("Plaque", 192, 192, Panel, 72);
            Color goldHi = Palette.Hex("#FFF0BE"), goldMid = Palette.Hex("#E9B443"), goldLo = Palette.Hex("#A8741E");
            Color Metal(float t) => t < 0.5f ? Color.Lerp(goldHi, goldMid, t * 2f) : Color.Lerp(goldMid, goldLo, t * 2f - 1f);
            s.frame = WriteSprite("PlaqueFrame", 192, 192, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f); float d = Panel(p); var q = Corner(p);
                float line = Mathf.Min(Mathf.Abs(d + 5f) - 4.6f, Mathf.Abs(d + 16f) - 1.2f);
                line = Mathf.Min(line, RoundBox(q, V(11, 11), V(7, 7), 1f)); // stud outside the steps
                var col = Metal(Mathf.Clamp01((d + 9.6f) / 9.2f)); col.a = Mathf.Clamp01(0.5f - line);
                return col;
            }, 72);
            s.pinstripe = WriteSprite("Pinstripe", 48, 48, (x, y) =>
            {
                float stripe = Mathf.Clamp01(1.4f - Mathf.Abs(x - 23.5f)), weave = (x + (x / 6 % 2 == 0 ? y : 47 - y)) % 6 < 3 ? 0.16f : 0f; // fine herringbone between the stripes
                return new Color(1f, 1f, 1f, Mathf.Max(stripe, weave));
            }, 0);
            // Title plate 640 × 128: stepped ends, brushed bevel.
            float Plate(Vector2 p) { float x = Mathf.Abs(p.x - 320f), y = Mathf.Abs(p.y - 64f); return Mathf.Min(Mathf.Min(Mathf.Max(x - 268f, y - 52f), Mathf.Max(x - 290f, y - 36f)), Mathf.Max(x - 312f, y - 18f)); }
            s.plate = WriteSprite("Plate", 640, 128, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f); float d = Plate(p), v = Mathf.Lerp(0.72f, 0.97f, p.y / 128f) + 0.05f * Mathf.Sin(p.x * 0.021f + p.y * 0.05f);
                if (d > -7f) v = p.y > 64f ? 1f : 0.55f; // bevel
                return new Color(v, v, v, Mathf.Clamp01(0.5f - d));
            }, 0);
            s.plateTrim = ShapeSprite("PlateTrim", 640, 128, p => Mathf.Min(Mathf.Abs(Plate(p) + 14f) - 1.4f, Mathf.Abs(Mathf.Abs(p.x - 320f) - 272f) + Mathf.Abs(p.y - 64f) - 9f), 0);
            s.rays = WriteSprite("Rays", 512, 512, (x, y) =>
            {
                var d = new Vector2(x - 255.5f, y - 255.5f) / 256f; float r = d.magnitude;
                float wedge = Mathf.Clamp01(0.5f + Mathf.Sin(Mathf.Atan2(d.y, d.x) * 14f) * r * 12f), fade = Mathf.Clamp01(1f - r); // crisp edges at any radius
                return new Color(1f, 1f, 1f, wedge * fade * fade * 0.9f);
            }, 0);
            BuildNote(s);
            s.coinStack = WriteSprite("CoinStack", 256, 224, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f); var col = Color.clear;
                var stacks = new[] { new Vector3(152f, 30f, 8f), new Vector3(72f, 22f, 5f), new Vector3(196f, 18f, 3f) }; // x, base, coins
                foreach (var st in stacks) for (int i = 0; i < (int)st.z; i++)
                {
                    float ox = st.x + (i * 37 % 5 - 2) * 1.6f, by = st.y + i * 17f; const float rx = 48f, ry = 15f;
                    float side = Mathf.Max(Mathf.Abs(p.x - ox) - rx, Mathf.Max(by - p.y, p.y - by - 15f));
                    float body = Mathf.Min(side, Mathf.Min(Ellipse(p, V(ox, by), V(rx, ry)), Ellipse(p, V(ox, by + 15f), V(rx, ry)))), top = Ellipse(p, V(ox, by + 15f), V(rx, ry));
                    float cover = Mathf.Clamp01(0.5f - body); if (cover <= 0f) continue;
                    float u = (p.x - ox) / rx; Color f = top < 0f ? Color.Lerp(goldHi, goldMid, 0.35f + 0.3f * u) : Color.Lerp(Metal(0.35f + 0.55f * Mathf.Abs(u + 0.35f)), goldLo, Mathf.Repeat(p.x - ox, 9f) < 2f ? 0.7f : 0f);
                    if (top < 0f && Mathf.Abs(Ellipse(p, V(ox, by + 15f), V(rx * 0.72f, ry * 0.72f))) < 1.2f) f = goldLo; if (body > -1.6f) f = Color.Lerp(goldLo, Color.black, 0.35f);
                    float a = Mathf.Max(col.a, cover); col = Color.Lerp(col.a > 0f ? col : f, f, cover); col.a = a;
                }
                return col;
            }, 0);
            s.divider = ShapeSprite("Divider", 512, 32, p =>
            {
                float x = Mathf.Abs(p.x - 256f), y = Mathf.Abs(p.y - 16f);
                return Mathf.Min(x + y - 12f, Mathf.Min(Mathf.Abs(x - 26f) + y - 6f, x > 38f ? y - Mathf.Lerp(1.8f, 0f, (x - 38f) / 216f) : 9f));
            }, 0);
        }

        static void EnsureTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath)) return;
            string pkg = null;
            foreach (var dir in Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*"))
            {
                var candidate = Path.Combine(dir, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(candidate)) { pkg = candidate; break; }
            }
            if (pkg == null) throw new Exception("TMP Essential Resources package not found in the ugui package.");
            AssetDatabase.ImportPackage(Path.GetFullPath(pkg), false);
            AssetDatabase.Refresh();
            // In batch mode the package import completes only after this method returns.
            throw new Exception("[CanyonRexDash] TMP Essential Resources were just queued for import; run the content build again.");
        }

        static TMP_FontAsset EnsureFontAsset(string fontPath, string assetPath, string assetName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing) return existing;

            AssetDatabase.ImportAsset(fontPath, ImportAssetOptions.ForceSynchronousImport);
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (!font) throw new Exception("Font not found: " + fontPath);
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 12, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = assetName;
            const string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~•…—–©×";
            fa.TryAddCharacters(chars, out _);
            AssetDatabase.CreateAsset(fa, assetPath);
            foreach (var tex in fa.atlasTextures)
            {
                if (!tex) continue;
                tex.name = assetName + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            fa.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        static Material FontMaterial(string name, TMP_FontAsset font, float outline, float dilate, bool underlay)
        {
            string path = $"{UiDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(font.material) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = font.material.shader;
            m.CopyPropertiesFromMaterial(font.material);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, outline);
            m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.16f, 0.06f, 0.15f, 1f));
            if (underlay)
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.12f, 0.03f, 0.1f, 0.85f));
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.75f);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.15f);
            }
            else
            {
                m.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ icons

        /// <summary>The two sprites of the power-up HUD.</summary>
        /// <summary>Distance to a dollar sign, <paramref name="h"/> = half its height.</summary>
        static float Dollar(Vector2 p, Vector2 c, float h)
        {
            var q = (p - c) / h; float r = 0.36f, w = 0.11f;
            float Arc(Vector2 o, bool upper)
            {
                var d = q - o; if (!upper) d = -d; // the lower bow is the upper one turned round
                float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; if (a < 0f) a += 360f;
                if (a >= 20f && a <= 270f) return Mathf.Abs(d.magnitude - r) - w;
                var e0 = new Vector2(Mathf.Cos(20f * Mathf.Deg2Rad), Mathf.Sin(20f * Mathf.Deg2Rad)) * r; var e1 = new Vector2(0f, -r);
                return Mathf.Min((d - e0).magnitude, (d - e1).magnitude) - w;
            }
            float s = Mathf.Min(Arc(new Vector2(0f, r), true), Arc(new Vector2(0f, -r), false));
            return Mathf.Min(s, Mathf.Max(Mathf.Abs(q.x) - 0.07f, Mathf.Abs(q.y) - 1f)) * h;
        }

        static void BuildNote(UiSkin s)
        {
            Color ink = Palette.Hex("#1F6B3C"), paper = Palette.Hex("#CFE9BE"), wash = Palette.Hex("#8FCB8A");
            s.note = WriteSprite("Note", 320, 150, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f); var m = V(160, 75); float d = RoundBox(p, m, V(157, 72), 8f);
                var col = Color.Lerp(paper, wash, 0.5f + 0.5f * Mathf.Sin(p.x * 0.05f + Mathf.Sin(p.y * 0.09f) * 1.6f));
                float line = Mathf.Min(Mathf.Abs(d + 9f) - 2f, Mathf.Abs(d + 17f) - 0.8f);
                line = Mathf.Min(line, Mathf.Abs(Ellipse(p, m, V(46, 46))) - 2.4f);
                foreach (float sx in new[] { 44f, 276f }) line = Mathf.Min(line, Mathf.Abs(Circle(p, V(sx, 75), 16f)) - 2f);
                float sign = Dollar(p, m, 26f);
                col = Color.Lerp(col, ink, Mathf.Clamp01(0.5f - Mathf.Min(line, sign))); if (d > -2.2f) col = ink; col.a = Mathf.Clamp01(0.5f - d);
                return col;
            }, 0);
        }

        internal static void BuildPowerUpSprites(UiSkin s)
        {
            BuildNote(s);
            s.magnet = Icon("Magnet", p =>
            {
                var q = Rot(p - new Vector2(64f, 64f), -0.6f); // open at the top right
                float arc = q.x < 0f ? Mathf.Abs(q.magnitude - 31f) - 13f : Mathf.Abs(Mathf.Abs(q.y) - 31f) - 13f;
                float u = Mathf.Max(arc, q.x - 38f);
                return Mathf.Max(u, 2.5f - Mathf.Abs(q.x - 18f)); // gap before the steel ends
            });
            s.board = Icon("Board", p =>
            {
                var q = Rot(p - new Vector2(64f, 72f), -0.2f);
                float bend = Mathf.Max(0f, Mathf.Abs(q.x) - 30f); q.y -= bend * bend * 0.03f;
                float deck = RoundBox(q, Vector2.zero, new Vector2(56, 8), 8);
                float jets = Mathf.Min(RoundBox(q, new Vector2(-28, -18), new Vector2(12, 4), 3), RoundBox(q, new Vector2(28, -18), new Vector2(12, 4), 3));
                float air = Mathf.Min(Seg(q, V(-28, -32), V(-28, -42), 3.5f), Seg(q, V(28, -32), V(28, -42), 3.5f));
                air = Mathf.Min(air, Mathf.Min(Mathf.Min(Seg(q, V(-40, -32), V(-42, -38), 3f), Seg(q, V(-16, -32), V(-14, -38), 3f)), Mathf.Min(Seg(q, V(16, -32), V(14, -38), 3f), Seg(q, V(40, -32), V(42, -38), 3f))));
                return Mathf.Min(deck, Mathf.Min(jets, air));
            });
            s.timerRing = ShapeSprite("TimerRing", 256, 256, p => Mathf.Abs(Circle(p, new Vector2(128, 128), 114f)) - 11f, 0);
            s.gun = Icon("Gun", p =>
            {
                float slide = Polygon(p, new[] { V(10, 74), V(10, 97), V(116, 97), V(118, 93), V(118, 74) }) - 1f;
                float sights = Mathf.Min(Polygon(p, new[] { V(104, 97), V(113, 97), V(110, 104), V(106, 104) }), RoundBox(p, new Vector2(16, 100), new Vector2(4, 4), 1));
                float frame = Polygon(p, new[] { V(8, 71), V(112, 71), V(112, 62), V(60, 62), V(50, 62), V(40, 16), V(12, 19), V(20, 58), V(4, 68) }) - 1f;
                float guard = Mathf.Max(Mathf.Abs(RoundBox(p, new Vector2(62, 52), new Vector2(14, 12), 8)) - 2.6f, p.y - 64f);
                float trigger = Seg(p, V(62, 62), V(60, 50), 2.4f);
                float solid = Mathf.Min(Mathf.Min(slide, sights), Mathf.Min(frame, Mathf.Min(guard, trigger)));
                float cuts = RoundBox(p, new Vector2(70, 91), new Vector2(11, 3.4f), 1);
                for (int i = 0; i < 4; i++) cuts = Mathf.Min(cuts, RoundBox(p, new Vector2(18 + i * 5.5f, 85), new Vector2(1.1f, 7.5f), 0.5f));
                return Mathf.Max(solid, -cuts);
            });
        }

        static void BuildIcons(UiSkin s)
        {
            BuildPowerUpSprites(s);
            var c = new Vector2(64, 64);
            s.pause = Icon("Pause", p => Mathf.Min(RoundBox(p, new Vector2(42, 64), new Vector2(12, 38), 5), RoundBox(p, new Vector2(86, 64), new Vector2(12, 38), 5)));
            s.play = Icon("Play", p => Polygon(p, new[] { V(44, 30), V(44, 98), V(100, 64) }) - 6f);
            s.home = Icon("Home", p =>
            {
                float roof = Polygon(p, new[] { V(18, 64), V(64, 106), V(110, 64) }) - 4f;
                float body = RoundBox(p, new Vector2(64, 42), new Vector2(32, 28), 4);
                float door = RoundBox(p, new Vector2(64, 30), new Vector2(10, 17), 3);
                return Mathf.Max(Mathf.Min(roof, body), -door);
            });
            s.retry = Icon("Retry", p =>
            {
                var d = p - c;
                float ring = Mathf.Abs(d.magnitude - 34f) - 9f;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                float gap = (ang > 18f && ang < 82f) ? 1f : -1f; // cut a wedge at the top-right
                float arc = gap > 0f ? Mathf.Max(ring, 4f) : ring;
                float a = 18f * Mathf.Deg2Rad;
                var P = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 34f;
                var dir = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float head = Polygon(p, new[] { P + dir * 26f, P + n * 24f - dir * 2f, P - n * 24f - dir * 2f }) - 2f;
                return Mathf.Min(arc, head);
            });
            s.gear = Icon("Gear", p =>
            {
                var d = p - c;
                float body = d.magnitude - 34f;
                float teeth = 1e9f;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var q = Rot(d, -a);
                    teeth = Mathf.Min(teeth, RoundBox(q, new Vector2(44, 0), new Vector2(12, 11), 3));
                }
                return Mathf.Max(Mathf.Min(body, teeth), -(d.magnitude - 14f));
            });
            s.trophy = Icon("Trophy", p =>
            {
                float cup = Mathf.Min(RoundBox(p, new Vector2(64, 92), new Vector2(32, 18), 3), Mathf.Max(Circle(p, new Vector2(64, 82), 32), p.y - 100f));
                float hl = Mathf.Max(Mathf.Abs(Circle(p, new Vector2(32, 86), 14)) - 5f, p.x - 36f);
                float hr = Mathf.Max(Mathf.Abs(Circle(p, new Vector2(96, 86), 14)) - 5f, 92f - p.x);
                float stem = RoundBox(p, new Vector2(64, 42), new Vector2(7, 12), 2);
                float bas = RoundBox(p, new Vector2(64, 24), new Vector2(28, 8), 3);
                return Mathf.Min(Mathf.Min(cup, Mathf.Min(hl, hr)), Mathf.Min(stem, bas));
            });
            s.podium = Icon("Podium", p => Mathf.Min(RoundBox(p, new Vector2(64, 50), new Vector2(17, 38), 3),
                Mathf.Min(RoundBox(p, new Vector2(29, 38), new Vector2(16, 26), 3), RoundBox(p, new Vector2(99, 31), new Vector2(16, 19), 3))));
            s.music = Icon("Music", p =>
            {
                float heads = Mathf.Min(Ellipse(p, new Vector2(40, 34), new Vector2(17, 13)), Ellipse(p, new Vector2(92, 46), new Vector2(17, 13)));
                float stems = Mathf.Min(RoundBox(p, new Vector2(54, 68), new Vector2(4, 34), 1), RoundBox(p, new Vector2(106, 80), new Vector2(4, 34), 1));
                float beam = Polygon(p, new[] { V(50, 96), V(110, 108), V(110, 120), V(50, 108) });
                return Mathf.Min(heads, Mathf.Min(stems, beam));
            });
            s.sound = Icon("Sound", p =>
            {
                float body = RoundBox(p, new Vector2(30, 64), new Vector2(12, 17), 3);
                float cone = Polygon(p, new[] { V(34, 47), V(64, 22), V(64, 106), V(34, 81) });
                var d = p - new Vector2(64, 64);
                float wedge = Mathf.Abs(d.y) - d.x * 0.95f;
                float w1 = Mathf.Max(Mathf.Abs(d.magnitude - 22f) - 5f, wedge);
                float w2 = Mathf.Max(Mathf.Abs(d.magnitude - 42f) - 5f, wedge);
                return Mathf.Min(Mathf.Min(body, cone), Mathf.Min(w1, w2));
            });
            s.vibrate = Icon("Vibrate", p =>
            {
                float phone = Mathf.Max(RoundBox(p, c, new Vector2(24, 40), 8), -RoundBox(p, new Vector2(64, 66), new Vector2(15, 28), 2));
                float l = Mathf.Min(Mathf.Min(Seg(p, V(24, 42), V(14, 54), 4), Seg(p, V(14, 54), V(24, 66), 4)), Mathf.Min(Seg(p, V(24, 66), V(14, 78), 4), Seg(p, V(14, 78), V(24, 90), 4)));
                float r = Mathf.Min(Mathf.Min(Seg(p, V(104, 42), V(114, 54), 4), Seg(p, V(114, 54), V(104, 66), 4)), Mathf.Min(Seg(p, V(104, 66), V(114, 78), 4), Seg(p, V(114, 78), V(104, 90), 4)));
                return Mathf.Min(phone, Mathf.Min(l, r));
            });
            s.lockIcon = Icon("Lock", p =>
            {
                float shackle = Mathf.Max(Mathf.Abs(Circle(p, new Vector2(64, 76), 24)) - 7f, 76f - p.y);
                float legs = Mathf.Min(RoundBox(p, new Vector2(40, 66), new Vector2(7, 10), 0), RoundBox(p, new Vector2(88, 66), new Vector2(7, 10), 0));
                float body = RoundBox(p, new Vector2(64, 42), new Vector2(38, 30), 8);
                float hole = Mathf.Min(Circle(p, new Vector2(64, 48), 9), RoundBox(p, new Vector2(64, 36), new Vector2(4, 11), 2));
                return Mathf.Min(Mathf.Min(shackle, legs), Mathf.Max(body, -hole));
            });
            s.coin = Icon("Coin", p =>
            {
                float disc = Circle(p, c, 54f);
                float ring = Mathf.Abs(Circle(p, c, 40f)) - 4f;
                float bar = RoundBox(p, c, new Vector2(7, 22), 3);
                return Mathf.Max(disc, -Mathf.Min(ring, bar));
            });
            s.gem = Icon("Gem", p =>
            {
                float g = Polygon(p, new[] { V(64, 18), V(110, 80), V(90, 106), V(38, 106), V(18, 80) }) - 2f;
                float facet = RoundBox(p, new Vector2(64, 80), new Vector2(50, 3), 0);
                return Mathf.Max(g, -facet);
            });
            s.cash = Icon("Cash", p =>
            {
                float note = Mathf.Max(RoundBox(p, V(56, 74), V(50, 30), 6), -Circle(p, V(56, 74), 14f));
                float under = Mathf.Max(RoundBox(p, V(72, 54), V(50, 30), 6), -RoundBox(p, V(56, 74), V(56, 36), 6));
                return Mathf.Min(note, under);
            });
            s.bag = Icon("MoneyBag", p =>
            {
                float body = Mathf.Min(Circle(p, V(64, 46), 40f), Polygon(p, new[] { V(30, 60), V(98, 60), V(76, 92), V(52, 92) }) - 3f);
                float top = Polygon(p, new[] { V(54, 101), V(74, 101), V(86, 118), V(64, 113), V(42, 118) }) - 3f;
                float upper = Mathf.Abs(Circle(p, V(64, 56), 11f)) - 4f, lower = Mathf.Abs(Circle(p, V(64, 34), 11f)) - 4f;
                upper = Mathf.Max(upper, -RoundBox(p, V(76, 50), V(12, 6), 0)); lower = Mathf.Max(lower, -RoundBox(p, V(52, 40), V(12, 6), 0));
                float sign = Mathf.Min(Mathf.Min(upper, lower), RoundBox(p, V(64, 45), V(3, 29), 2));
                return Mathf.Min(Mathf.Max(body, -sign), top);
            });
            s.goldBar = Icon("GoldBar", p =>
            {
                float front = Polygon(p, new[] { V(10, 28), V(88, 28), V(74, 74), V(24, 74) }) - 2f;
                float top = Polygon(p, new[] { V(28, 82), V(76, 82), V(98, 100), V(50, 100) }) - 2f;
                float side = Polygon(p, new[] { V(96, 32), V(120, 52), V(106, 94), V(83, 76) }) - 1f;
                return Mathf.Min(front, Mathf.Min(top, side));
            });
            s.crown = Icon("Crown", p =>
            {
                float body = Polygon(p, new[] { V(22, 40), V(106, 40), V(114, 90), V(86, 66), V(64, 104), V(42, 66), V(14, 90) }) - 2f;
                float tips = Mathf.Min(Circle(p, V(64, 108), 8f), Mathf.Min(Circle(p, V(14, 94), 8f), Circle(p, V(114, 94), 8f)));
                return Mathf.Min(Mathf.Min(body, tips), RoundBox(p, V(64, 26), V(43, 7), 3));
            });
            s.star = Icon("Star", p => Polygon(p, StarPoints(c + new Vector2(0, -2), 56f, 24f)) - 4f);
            s.close = Icon("Close", p => Mathf.Min(Seg(p, V(36, 36), V(92, 92), 11), Seg(p, V(36, 92), V(92, 36), 11)));
            s.check = Icon("Check", p => Mathf.Min(Seg(p, V(26, 66), V(52, 40), 11), Seg(p, V(52, 40), V(102, 92), 11)));
            s.bolt = Icon("Bolt", p => Polygon(p, new[] { V(76, 120), V(28, 60), V(60, 60), V(48, 8), V(100, 74), V(68, 74) }) - 2f);
            s.flag = Icon("Flag", p => Mathf.Min(Seg(p, V(32, 16), V(32, 112), 6), Polygon(p, new[] { V(36, 112), V(104, 102), V(90, 86), V(104, 70), V(36, 70) }) - 2f));
            s.user = Icon("User", p => Mathf.Min(Circle(p, new Vector2(64, 86), 24), Mathf.Max(Circle(p, new Vector2(64, 18), 44), 14f - p.y)));
            s.exit = Icon("Exit", p =>
            {
                float door = Mathf.Max(RoundBox(p, new Vector2(44, 64), new Vector2(28, 46), 5), -RoundBox(p, new Vector2(44, 64), new Vector2(17, 35), 2));
                door = Mathf.Max(door, -RoundBox(p, new Vector2(70, 64), new Vector2(8, 16), 0)); // gap where the arrow exits
                float arrow = Mathf.Min(Seg(p, V(56, 64), V(100, 64), 7), Polygon(p, new[] { V(94, 88), V(122, 64), V(94, 40) }) - 1f);
                return Mathf.Min(door, arrow);
            });
        }

        static Vector2[] StarPoints(Vector2 c, float outer, float inner)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return pts;
        }

        static Sprite Icon(string name, Func<Vector2, float> sdf) =>
            WriteSprite("Icons/Icon_" + name, 128, 128, (x, y) => new Color(1f, 1f, 1f, Cover(sdf, x, y)), 0);

        static Sprite ShapeSprite(string name, int w, int h, Func<Vector2, float> sdf, int border) =>
            WriteSprite(name, w, h, (x, y) => new Color(1f, 1f, 1f, Cover(sdf, x, y)), border);

        /// <summary>Anti-aliased coverage of an SDF at a pixel centre.</summary>
        static float Cover(Func<Vector2, float> sdf, int x, int y) => Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f)));

        // ------------------------------------------------------------------ SDF primitives

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Vector2 Rot(Vector2 v, float a) => new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));
        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Ellipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var d = p - c;
            float k = new Vector2(d.x / r.x, d.y / r.y).magnitude;
            return (k - 1f) * Mathf.Min(r.x, r.y);
        }

        static float RoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - (half - new Vector2(r, r));
            var m = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return m.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        /// <summary>Signed distance to a simple polygon (Inigo Quilez).</summary>
        static float Polygon(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i];
                var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        // ------------------------------------------------------------------ texture IO

        static Sprite WriteSprite(string name, int w, int h, Func<int, int, Color> pixel, int border)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = pixel(x, y);
            string path = $"{UiDir}/{name}.png";
            SavePng(path, w, h, px);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.spriteBorder = new Vector4(border, border, border, border);
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void SavePng(string path, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static void EnsureFolder(string dir)
        {
            var parts = dir.Split('/');
            var path = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = path + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(path, parts[i]);
                path = next;
            }
        }

        // ================================================================== renders (need a GPU: run without -nographics)

        public static bool CanRender => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        /// <summary>Renders the rex in a 3/4 pose with a transparent background (two-pass alpha recovery).</summary>
        public static Sprite RenderRexEmblem(GameObject rex) => RenderCharacter(rex, "RexEmblem", new Vector3(2.6f, 0.75f, -3.6f));

        /// <summary>Sheru facing the player, for the results popup.</summary>
        public static Sprite RenderBoss(GameObject rex) => RenderCharacter(rex, "SheruFront", new Vector3(4.44f, 0.3f, -0.35f));

        static Sprite RenderCharacter(GameObject rex, string file, Vector3 from)
        {
            if (!CanRender) { Debug.LogWarning("[CanyonRexDash] No GPU: " + file + " not rendered."); return AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/{file}.png"); }
            const int size = 768;
            var hidden = new List<Renderer>();
            foreach (var r in rex.GetComponentsInChildren<Renderer>(true))
                if (r is ParticleSystemRenderer || r.GetComponent<BlobShadow>()) { if (r.enabled) { r.enabled = false; hidden.Add(r); } }
            var layers = SetLayer(rex, RenderLayer);
            var px = RenderTransparent(size, size, cam =>
            {
                cam.fieldOfView = 26f;
                float top = 0f; // centre on the character, whatever its height
                foreach (var r in rex.GetComponentsInChildren<Renderer>())
                    if (r.enabled) top = Mathf.Max(top, r is SkinnedMeshRenderer sk ? sk.sharedMesh.bounds.max.y : r.bounds.max.y - rex.transform.position.y); // a skin's own bounds are padded
                var target = rex.transform.position + new Vector3(0.08f, top * 0.5f, 0f);
                cam.transform.position = target + from;
                cam.transform.LookAt(target);
                cam.cullingMask = 1 << RenderLayer;
            });
            RestoreLayers(layers);
            foreach (var r in hidden) r.enabled = true;
            string path = $"{UiDir}/{file}.png";
            SavePng(path, size, size, px);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = true;
            imp.alphaIsTransparency = true;
            imp.isReadable = true;
            imp.maxTextureSize = 1024;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Renders a stage-card thumbnail from the real scenery at the stage's first palette.</summary>
        public static Sprite RenderThumbnail(StageId id, EnvironmentDirector director, StageEnvironment env, Palette[] palettes, Camera mainCam)
        {
            string path = $"{UiDir}/Thumb_{id}.png";
            if (!CanRender) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            const int w = 552, h = 352; // matches the stage card's thumbnail window
            director.SetStage(env, palettes);
            var oldSky = RenderSettings.skybox;
            var sky = oldSky ? new Material(oldSky) : null;
            if (sky) RenderSettings.skybox = sky;
            director.PreviewPalette(palettes[0], sky);
            var shadows = director.sun ? director.sun.shadows : LightShadows.None;
            if (director.sun) director.sun.shadows = LightShadows.None;
            // Side view, as in the game.
            var bendId = Shader.PropertyToID("_CRD_Bend");
            Shader.SetGlobalVector(bendId, Vector4.zero);
            var px = RenderOpaque(w, h, cam =>
            {
                cam.CopyFrom(mainCam);
                cam.fieldOfView = 46f;
                var pos = new Vector3(2.4f, 2.4f, -7.6f);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(2.4f, 1.7f, 0f) - pos));
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.cullingMask = ~(1 << RenderLayer);
            });
            Shader.SetGlobalVector(bendId, Vector4.zero);
            if (director.sun) director.sun.shadows = shadows;
            RenderSettings.skybox = oldSky;
            if (sky) Object.DestroyImmediate(sky);
            SavePng(path, w, h, px);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>App icon: sunset disc, mesa silhouettes and the rex emblem. Sets default + Android adaptive icons.</summary>
        public static void BuildAppIcon(Sprite emblem)
        {
            const int n = 1024;
            Color[] rex = null;
            int rw = 0, rh = 0;
            if (emblem)
            {
                var t = emblem.texture;
                rw = t.width; rh = t.height;
                rex = t.GetPixels();
            }

            Color Background(float u, float v, bool withSun)
            {
                var top = new Color(1f, 0.72f, 0.33f);
                var mid = new Color(1f, 0.45f, 0.25f);
                var low = new Color(0.55f, 0.19f, 0.36f);
                var c = v > 0.5f ? Color.Lerp(mid, top, (v - 0.5f) * 2f) : Color.Lerp(low, mid, v * 2f);
                if (withSun)
                {
                    float d = new Vector2(u - 0.5f, v - 0.56f).magnitude;
                    float disc = Mathf.Clamp01((0.3f - d) * n);
                    c = Color.Lerp(c, new Color(1f, 0.9f, 0.55f), disc * 0.95f);
                    c = Color.Lerp(c, new Color(1f, 0.85f, 0.5f), Mathf.Clamp01(1f - d / 0.45f) * 0.25f);
                }
                // Mesa silhouettes (two layers).
                float far = 0.3f + 0.05f * Mathf.Sin(u * 9f + 1f) + (Mathf.Abs(u - 0.22f) < 0.12f ? 0.08f : 0f);
                if (v < far) c = Color.Lerp(c, new Color(0.62f, 0.24f, 0.3f), 0.85f);
                float near = 0.17f + 0.03f * Mathf.Sin(u * 13f) + (Mathf.Abs(u - 0.8f) < 0.1f ? 0.1f : 0f);
                if (v < near) c = new Color(0.36f, 0.13f, 0.24f);
                c.a = 1f;
                return c;
            }

            Color SampleRex(float u, float v)
            {
                if (rex == null || u < 0f || v < 0f || u >= 1f || v >= 1f) return Color.clear;
                float x = u * (rw - 1), y = v * (rh - 1);
                int x0 = (int)x, y0 = (int)y;
                int x1 = Mathf.Min(x0 + 1, rw - 1), y1 = Mathf.Min(y0 + 1, rh - 1);
                float fx = x - x0, fy = y - y0;
                var a = Color.Lerp(rex[y0 * rw + x0], rex[y0 * rw + x1], fx);
                var b = Color.Lerp(rex[y1 * rw + x0], rex[y1 * rw + x1], fx);
                return Color.Lerp(a, b, fy);
            }

            Color Over(Color dst, Color src) => new Color(
                Mathf.Lerp(dst.r, src.r, src.a), Mathf.Lerp(dst.g, src.g, src.a), Mathf.Lerp(dst.b, src.b, src.a),
                src.a + dst.a * (1f - src.a));

            // Full icon: rex fills ~90%.
            var full = new Color[n * n];
            var bgOnly = new Color[n * n];
            var fg = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                var bg = Background(u, v, true);
                bgOnly[y * n + x] = bg;
                var r = SampleRex((u - 0.04f) / 0.96f, (v + 0.02f) / 0.96f);
                full[y * n + x] = Over(bg, r);
                // Adaptive foreground: content must sit inside the central 66% safe zone.
                var rf = SampleRex((u - 0.17f) / 0.66f, (v - 0.15f) / 0.66f);
                fg[y * n + x] = rf;
            }

            string iconPath = UiDir + "/AppIcon.png";
            string bgPath = UiDir + "/AppIcon_Background.png";
            string fgPath = UiDir + "/AppIcon_Foreground.png";
            SavePng(iconPath, n, n, full);
            SavePng(bgPath, n, n, bgOnly);
            SavePng(fgPath, n, n, fg);
            foreach (var p in new[] { iconPath, bgPath, fgPath })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = p == fgPath;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            var bgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);
            var fgTex = AssetDatabase.LoadAssetAtPath<Texture2D>(fgPath);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var pi in icons)
                {
                    if (pi.minLayerCount >= 2)
                    {
                        // Adaptive: background, foreground, then (Android 13+) monochrome = foreground silhouette.
                        var layers = new Texture2D[pi.minLayerCount];
                        for (int l = 0; l < layers.Length; l++) layers[l] = l == 0 ? bgTex : fgTex;
                        pi.SetTextures(layers);
                    }
                    else pi.SetTexture(icon);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        // ------------------------------------------------------------------ render helpers

        static Color[] RenderOpaque(int w, int h, Action<Camera> setup)
        {
            var go = new GameObject("~CaptureCam");
            var cam = go.AddComponent<Camera>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            setup(cam);
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var px = Capture(cam, w, h);
            Object.DestroyImmediate(go);
            return px;
        }

        static Color[] RenderTransparent(int w, int h, Action<Camera> setup)
        {
            var go = new GameObject("~CaptureCam");
            var cam = go.AddComponent<Camera>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            setup(cam);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var black = Capture(cam, w, h);
            cam.backgroundColor = Color.white;
            var white = Capture(cam, w, h);
            Object.DestroyImmediate(go);

            var outPx = new Color[w * h];
            for (int i = 0; i < outPx.Length; i++)
            {
                var b = black[i];
                var wt = white[i];
                float a = 1f - Mathf.Max(wt.r - b.r, Mathf.Max(wt.g - b.g, wt.b - b.b));
                a = Mathf.Clamp01(a);
                outPx[i] = a > 0.004f ? new Color(Mathf.Clamp01(b.r / a), Mathf.Clamp01(b.g / a), Mathf.Clamp01(b.b / a), a) : Color.clear;
            }
            return outPx;
        }

        static Color[] Capture(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            // The first frames of a fresh camera can be black / missing history-based effects: warm up.
            for (int i = 0; i < 4; i++) cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            var px = tex.GetPixels();
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            return px;
        }

        static List<(GameObject, int)> SetLayer(GameObject root, int layer)
        {
            var list = new List<(GameObject, int)>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                list.Add((t.gameObject, t.gameObject.layer));
                t.gameObject.layer = layer;
            }
            return list;
        }

        static void RestoreLayers(List<(GameObject, int)> list)
        {
            foreach (var (go, layer) in list) go.layer = layer;
        }
    }
}
