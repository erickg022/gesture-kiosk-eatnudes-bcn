using UnityEngine;

[CreateAssetMenu(fileName = "NewMenuCategory", menuName = "NUDES/Menu Category")]
public class MenuCategory : ScriptableObject
{
    public string categoryName;
    public Sprite icon;
    public MenuItem[] items;

    [Tooltip("Spoken name used for accessibility TTS")]
    public string audioLabel;

    [Tooltip("Spatial hint spoken to the user, e.g. 'top left', 'center right'")]
    public string positionHint;
}
