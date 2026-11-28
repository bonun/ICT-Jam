using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public class ItemDef
{
    public string id;
    public string label;
    [Tooltip("Final art. If empty, a coloured tile with the label is shown.")]
    public Sprite sprite;
    public Color color = Color.gray;
    public Vector2 size = new Vector2(112, 112);
}

/// <summary>
/// Every item in the game (Triple T, magnifier, diamond, heart, glasses, mug...). One place
/// creates their UI, so items look the same in posts, in comments and as rewards.
/// </summary>
public class ItemCatalog : MonoBehaviour
{
    public static ItemCatalog Instance { get; private set; }

    public Font font;
    [Tooltip("Rounded tile used for items without art.")]
    public Sprite tileSprite;
    public List<ItemDef> items = new List<ItemDef>();

    void Awake() => Instance = this;

    public ItemDef Get(string id) => items.Find(i => i.id == id);

    public DraggableItem Create(string id, Transform parent) => Create(Get(id), parent, font, tileSprite);

    /// <summary>Builds a draggable item. Works in edit mode too (the scene builder uses it).</summary>
    public static DraggableItem Create(ItemDef def, Transform parent, Font font, Sprite tile)
    {
        if (def == null) { Debug.LogError("Unknown item"); return null; }
        // Root = logic: an invisible hit area that follows the finger exactly.
        var go = new GameObject("Item_" + def.id, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = def.size;
        var hit = go.AddComponent<Image>();
        hit.color = Color.clear;

        // Visual = look: lags behind the root (ItemVisual), with its own shadow under the art.
        var visualRt = Child("Visual", rt);
        var visual = visualRt.gameObject.AddComponent<ItemVisual>();
        var shadowRt = Child("Shadow", visualRt);
        var shadow = shadowRt.gameObject.AddComponent<Image>();
        shadow.raycastTarget = false;
        shadow.color = new Color(0, 0, 0, 0.18f);
        var artRt = Child("Art", visualRt);
        var img = artRt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        visual.art = img;
        visual.shadow = shadowRt;

        if (def.sprite)
        {
            img.sprite = def.sprite;
            img.preserveAspect = true;
            shadow.sprite = def.sprite;
            shadow.preserveAspect = true;
        }
        else
        {
            // Placeholder: coloured sticker tile with the item's name.
            img.sprite = tile;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 31f / 20f;
            img.color = def.color;
            shadow.sprite = tile;
            shadow.type = Image.Type.Sliced;
            shadow.pixelsPerUnitMultiplier = 31f / 20f;
            var outline = artRt.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(3, -3);

            var label = new GameObject("Label", typeof(RectTransform));
            var lrt = (RectTransform)label.transform;
            lrt.SetParent(artRt, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(6, 6); lrt.offsetMax = new Vector2(-6, -6);
            var t = label.AddComponent<Text>();
            t.font = font; t.text = def.label; t.fontSize = 15; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var s = label.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.5f);
        }

        var item = go.AddComponent<DraggableItem>();
        item.itemId = def.id;
        item.visual = visual;
        return item;
    }

    static RectTransform Child(string name, RectTransform parent)
    {
        var c = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        c.SetParent(parent, false);
        c.anchorMin = Vector2.zero; c.anchorMax = Vector2.one;
        c.offsetMin = c.offsetMax = Vector2.zero;
        return c;
    }
}
