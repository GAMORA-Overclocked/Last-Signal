using UnityEngine;

/// <summary>
/// One of Sunil's notes. Reading it opens the page; unread pages hiss faintly through the
/// radio static as the player gets close, as if the island wants them found.
/// </summary>
public class JournalPage : Interactable
{
    [SerializeField] private string title = "Sunil's notes";
    [SerializeField] private string date = "";
    [SerializeField, TextArea(6, 20)] private string body = "";
    [SerializeField] private string signature = "- Sunil";
    [Tooltip("Shown once the page is put down, such as a new objective hint.")]
    [SerializeField] private string afterReading = "";
    [Tooltip("Within this distance an unread page whispers through the static.")]
    [SerializeField, Min(1f)] private float whisperRange = 16f;
    [SerializeField] private Light glow;
    [Tooltip("Replaces the usual \"Read Sunil's note\" prompt, for things that aren't notes.")]
    [SerializeField] private string prompt = "";

    private bool read;
    private Transform listener;

    public bool IsRead => read;

    public override string Prompt => !string.IsNullOrEmpty(prompt) ? prompt
        : read ? "Read Sunil's note again" : "Read Sunil's note";

    public override void Interact()
    {
        JournalReader.Show(title, date, body, signature, () =>
        {
            if (!read && !string.IsNullOrEmpty(afterReading))
                QuestManager.Instance?.Announce(afterReading);
            read = true;
        });
    }

    private void Update()
    {
        if (glow != null)
            glow.intensity = read ? 0f : 0.6f + 0.25f * Mathf.Sin(Time.time * 2.2f);

        if (read || GameState.InTitle || ModalScreen.IsOpen || PauseMenu.IsPaused)
            return;
        if (listener == null)
        {
            var player = GameObject.FindWithTag("Player");
            listener = player != null ? player.transform : null;
            if (listener == null)
                return;
        }

        float distance = Vector3.Distance(listener.position, transform.position);
        float near = Mathf.Clamp01(1f - distance / whisperRange);
        if (near > 0f)
            SignalAudio.Instance.Set(near * near * 0.45f, near * near * near * 0.35f);
    }
}
