using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Thai mark placement for legacy UI Text. Unity's Text does no OpenType mark positioning, and
/// Prompt has no Thai positional (PUA) glyphs, so tone marks ่ ้ ๊ ๋ ์ are drawn at the low
/// position: they collide with upper vowels (ที่, เกี่ยว, ปี้, น้ำ) and sit on the tail of tall
/// consonants ป ฝ ฟ ฬ (ปู่, ฟ้า). This mesh effect moves those glyph quads after layout:
///   tone mark above an upper vowel (or before ำ)  -> raised by <see cref="raiseEm"/>
///   tone mark / upper vowel on a tall consonant   -> moved left by <see cref="tallShiftEm"/>
/// Added automatically to every Text in a scene (and by the code that builds comment rows,
/// hint bars...), so there is no setup. Amounts are in ems of the Text's font size.
/// </summary>
[RequireComponent(typeof(Text))]
public class ThaiTextFix : BaseMeshEffect
{
    [Tooltip("How far a tone mark goes up when an upper vowel is under it (ems).")]
    public float raiseEm = 0.17f;
    [Tooltip("How far marks go left on ป ฝ ฟ ฬ, clear of the tall tail (ems).")]
    public float tallShiftEm = 0.12f;

    Text text;

    // ---- automatic setup ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        ApplyAll();
        // Texts built in Start (settings, counters, overlays) exist one frame later.
        var go = new GameObject("ThaiTextFixPass") { hideFlags = HideFlags.HideAndDontSave };
        go.AddComponent<LatePass>();
    }

    class LatePass : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return null;
            ApplyAll();
            Destroy(gameObject);
        }
    }

    public static void ApplyAll()
    {
        foreach (var t in FindObjectsByType<Text>(FindObjectsInactive.Include)) Apply(t);
    }

    /// <summary>Adds the fix to a Text (no-op if it has it already).</summary>
    public static void Apply(Text t)
    {
        if (t && !t.GetComponent<ThaiTextFix>()) t.gameObject.AddComponent<ThaiTextFix>();
    }

    // ---- mesh ----

    static readonly Regex Tag = new Regex(@"\G</?(b|i|size|color|material|quad)(=[^>]*)?>", RegexOptions.Compiled);
    static readonly List<int> map = new List<int>();
    static readonly List<int> alt = new List<int>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        if (!text) text = GetComponent<Text>();
        string s = text ? text.text : null;
        if (string.IsNullOrEmpty(s) || !HasThaiMark(s)) return;

        // Which character each glyph quad belongs to. Whitespace and rich-text tags make no quads
        // (current Unity); fall back to counting whitespace if the totals don't match.
        int quads = vh.currentVertCount / 4;
        Visible(s, text.supportRichText, false, map);
        if (map.Count != quads)
        {
            Visible(s, text.supportRichText, true, alt);
            if (alt.Count == quads) { map.Clear(); map.AddRange(alt); }
        }

        float size = text.resizeTextForBestFit && text.pixelsPerUnit > 0f
            ? text.cachedTextGenerator.fontSizeUsedForBestFit / text.pixelsPerUnit
            : text.fontSize;
        var v = new UIVertex();
        int n = Mathf.Min(quads, map.Count);
        for (int q = 0; q < n; q++)
        {
            Vector2 off = Offset(s, map[q]) * size;
            if (off == Vector2.zero) continue;
            for (int k = 0; k < 4; k++)
            {
                vh.PopulateUIVertex(ref v, q * 4 + k);
                v.position += (Vector3)off;
                vh.SetUIVertex(v, q * 4 + k);
            }
        }
    }

    // Offset of the glyph for s[i], in ems.
    Vector2 Offset(string s, int i)
    {
        char c = s[i];
        bool tone = IsTone(c), upper = IsUpperVowel(c);
        if (!tone && !upper) return Vector2.zero;
        var off = Vector2.zero;
        if (tone)
        {
            bool overVowel = i > 0 && IsUpperVowel(s[i - 1]);
            bool beforeAm = i + 1 < s.Length && s[i + 1] == 'ำ';      // น้ำ: the tone sits over ำ's circle
            if (overVowel || beforeAm) off.y += raiseEm;
        }
        if (IsTall(BaseOf(s, i))) off.x -= tallShiftEm;
        return off;
    }

    // The consonant a mark belongs to: walk back over the other marks and vowels on it.
    static char BaseOf(string s, int i)
    {
        for (int j = i - 1; j >= 0; j--)
        {
            char p = s[j];
            if (IsTone(p) || IsUpperVowel(p) || IsLowerVowel(p)) continue;
            return p;
        }
        return '\0';
    }

    static void Visible(string s, bool rich, bool keepWhitespace, List<int> outMap)
    {
        outMap.Clear();
        for (int i = 0; i < s.Length; i++)
        {
            if (rich && s[i] == '<')
            {
                var m = Tag.Match(s, i);
                if (m.Success) { i += m.Length - 1; continue; }
            }
            if (!keepWhitespace && char.IsWhiteSpace(s[i])) continue;
            if (s[i] == '\n' || s[i] == '\r') continue;
            outMap.Add(i);
        }
    }

    static bool HasThaiMark(string s)
    {
        foreach (char c in s) if (IsTone(c) || IsUpperVowel(c)) return true;
        return false;
    }

    static bool IsTone(char c) => c >= '่' && c <= '์';                            // ่ ้ ๊ ๋ ์
    static bool IsUpperVowel(char c) => c == 'ั' || (c >= 'ิ' && c <= 'ื') ||   // ั ิ ี ึ ื
                                        c == '็' || c == 'ํ';                         // ็ ํ
    static bool IsLowerVowel(char c) => c >= 'ุ' && c <= 'ฺ';                         // ุ ู ฺ
    static bool IsTall(char c) => c == 'ป' || c == 'ฝ' || c == 'ฟ' || c == 'ฬ';   // ป ฝ ฟ ฬ
}
