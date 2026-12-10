using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A menu entry in the survival style: plain caps text that, when hovered or selected with
/// keys or a pad, gains a dark slab, an orange edge and a small nudge to the right.
/// </summary>
public class MenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    private Image background;
    private RectTransform edge;
    private RectTransform label;
    private Text text;
    private bool selected;
    private float amount;

    public Button Button { get; private set; }

    public static MenuButton Create(Transform parent, string caption, Action onClick, float width = 420f, float height = 58f)
    {
        RectTransform root = UIKit.Box(caption, parent, Color.clear, raycast: true);
        root.sizeDelta = new Vector2(width, height);
        var layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = width;
        layout.preferredHeight = height;

        var button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        RectTransform edge = UIKit.Box("Edge", root, UIKit.Accent);
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = new Vector2(0f, 1f);
        edge.pivot = new Vector2(0f, 0.5f);
        edge.sizeDelta = new Vector2(0f, 0f);

        Text text = UIKit.Label("Text", root, caption.ToUpperInvariant(), UIKit.Bold, 34, UIKit.TextDim);
        UIKit.Fill(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(22f, 0f);

        var item = root.gameObject.AddComponent<MenuButton>();
        item.Button = button;
        item.background = root.GetComponent<Image>();
        item.edge = edge;
        item.label = text.rectTransform;
        item.text = text;
        return item;
    }

    public void OnSelect(BaseEventData eventData) => selected = true;

    public void OnDeselect(BaseEventData eventData) => selected = false;

    // Hovering moves the selection, so mouse and keyboard never show two highlights.
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (EventSystem.current != null && Button.interactable)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    private void OnDisable()
    {
        selected = false;
        amount = 0f;
        Apply();
    }

    private void Update()
    {
        // Menus also run while the game is paused, so use unscaled time.
        amount = Mathf.MoveTowards(amount, selected ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        Apply();
    }

    private void Apply()
    {
        if (background == null)
            return;
        float t = 1f - Mathf.Pow(1f - amount, 2f);
        background.color = new Color(UIKit.SlabLight.r, UIKit.SlabLight.g, UIKit.SlabLight.b, UIKit.SlabLight.a * t);
        edge.sizeDelta = new Vector2(6f * t, 0f);
        label.offsetMin = new Vector2(22f + 10f * t, 0f);
        text.color = Color.Lerp(UIKit.TextDim, Color.white, t);
    }
}
