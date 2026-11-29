using UnityEngine;

/// <summary>
/// The sounds of one feed post: <see cref="before"/> loops while the post is unsolved,
/// <see cref="after"/> once its FeedPuzzle is solved. Either may be empty (silence).
/// FeedSound plays them on the phone the player touched last.
/// </summary>
public class PostSound : MonoBehaviour
{
    public AudioClip before;
    public AudioClip after;
    [Tooltip("Off: each sound plays once and then stays quiet (Flashbang: its bang plays once per visit).")]
    public bool loop = true;
}
