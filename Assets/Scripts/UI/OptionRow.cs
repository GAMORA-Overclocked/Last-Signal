using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One line of the settings screen: a caption on the left and a value on the right that
/// left/right (keys, stick or the arrows with the mouse) steps through. Looks like a
/// <see cref="MenuButton"/> when selected. A slider row also shows a fill bar.
/// </summary>
public class OptionRow : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler,
    IPointerClickHandler, IMoveHandler, ISubmitHandler
{
    private const float ValueWidth = 300f;

    private Func<string> describe;
    private Func<float> fraction;
    private Action<int> step;

    private Image background;
    private RectTransform edge;
    private Text caption;
    private Text value;
    private Text left;
    private Text right;
    private RectTransform fill;
    private bool selected;
    private float amount;

    public Selectable Selectable { get; private set; }

    /// <param name="describe">Text for the current value.</param>
    /// <param name="step">Called with -1 or +1.</param>
    /// <param name="fraction">0..1 for a slider bar, or null for a plain choice.</param>
    public static OptionRow Create(Transform parent, string label, Func<string> describe, Action<int> step,
        Func<float> fraction = null, float width = 760f, float height = 58f)
    {
        RectTransform root = UIKit.Box(label, parent, Color.clear, raycast: true);
        root.sizeDelta = new Vector2(width, height);
        var layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = width;
        layout.preferredHeight = height;

        // A plain Selectable gives up/down navigation; left/right is handled here.
        var selectable = root.gameObject.AddComponent<Selectable>();
        selectable.transition = Selectable.Transition.None;
        selectable.navigation = new Navigation { mode = Navigation.Mode.Vertical };

        RectTransform edge = UIKit.Box("Edge", root, UIKit.Accent);
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = new Vector2(0f, 1f);
        edge.pivot = new Vector2(0f, 0.5f);
        edge.sizeDelta = Vector2.zero;

        Text caption = UIKit.Label("Caption", root, label.ToUpperInvariant(), UIKit.Bold, 30, UIKit.TextDim);
        UIKit.Fill(caption.rectTransform);
        caption.rectTransform.offsetMin = new Vector2(22f, 0f);

        RectTransform valueArea = UIKit.Empty("Value", root);
        valueArea.anchorMin = new Vector2(1f, 0f);
        valueArea.anchorMax = new Vector2(1f, 1f);
        valueArea.pivot = new Vector2(1f, 0.5f);
        valueArea.sizeDelta = new Vector2(ValueWidth, 0f);
        valueArea.anchoredPosition = new Vector2(-14f, 0f);

        Text leftArrow = UIKit.Label("Left", valueArea, "<", UIKit.Bold, 30, UIKit.TextFaint, TextAnchor.MiddleLeft);
        UIKit.Fill(leftArrow.rectTransform);
        Text rightArrow = UIKit.Label("Right", valueArea, ">", UIKit.Bold, 30, UIKit.TextFaint, TextAnchor.MiddleRight);
        UIKit.Fill(rightArrow.rectTransform);
        Text valueText = UIKit.Label("Text", valueArea, "", UIKit.SemiBold, 28, UIKit.Text, TextAnchor.MiddleCenter);
        UIKit.Fill(valueText.rectTransform);

        RectTransform fillBar = null;
        if (fraction != null)
        {
            RectTransform track = UIKit.Box("Track", valueArea, new Color(1f, 1f, 1f, 0.12f));
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.offsetMin = new Vector2(30f, 8f);
            track.offsetMax = new Vector2(-30f, 12f);
            fillBar = UIKit.Box("Fill", track, UIKit.Accent);
            fillBar.anchorMin = Vector2.zero;
            fillBar.anchorMax = new Vector2(0f, 1f);
            fillBar.offsetMin = fillBar.offsetMax = Vector2.zero;
        }

        var row = root.gameObject.AddComponent<OptionRow>();
        row.Selectable = selectable;
        row.describe = describe;
        row.fraction = fraction;
        row.step = step;
        row.background = root.GetComponent<Image>();
        row.edge = edge;
        row.caption = caption;
        row.value = valueText;
        row.left = leftArrow;
        row.right = rightArrow;
        row.fill = fillBar;
        row.Refresh();
        return row;
    }

    public void Refresh()
    {
        value.text = describe().ToUpperInvariant();
        if (fill != null)
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction()), 1f);
    }

    private void Step(int direction)
    {
        step(direction);
        Refresh();
    }

    public void OnSelect(BaseEventData eventData) => selected = true;

    public void OnDeselect(BaseEventData eventData) => selected = false;

    public void OnPointerEnter(PointerEventData eventData) =>
        EventSystem.current?.SetSelectedGameObject(gameObject);

    public void OnMove(AxisEventData eventData)
    {
        if (eventData.moveDir == MoveDirection.Left)
            Step(-1);
        else if (eventData.moveDir == MoveDirection.Right)
            Step(1);
    }

    // Enter or A steps forward, which is handy for on/off choices.
    public void OnSubmit(BaseEventData eventData) => Step(1);

    // Clicking the left part of the value goes back, anywhere else goes forward.
    public void OnPointerClick(PointerEventData eventData)
    {
        var rect = (RectTransform)value.transform.parent;
        bool back = RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position,
                        eventData.pressEventCamera, out Vector2 local)
                    && local.x >= rect.rect.xMin && local.x < rect.rect.center.x;
        Step(back ? -1 : 1);
    }

    private void OnDisable()
    {
        selected = false;
        amount = 0f;
        Apply();
    }

    private void Update()
    {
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
        caption.rectTransform.offsetMin = new Vector2(22f + 10f * t, 0f);
        caption.color = Color.Lerp(UIKit.TextDim, Color.white, t);
        Color arrow = Color.Lerp(UIKit.TextFaint, UIKit.Accent, t);
        left.color = right.color = arrow;
    }
}
