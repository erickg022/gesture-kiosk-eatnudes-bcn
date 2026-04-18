using System.Collections.Generic;

public enum KioskPanel
{
    Welcome,
    Category,
    Item,
    Size,
    Cart,
    Receipt
}

/// <summary>
/// Global state container for the NUDES BCN kiosk session.
/// Plain static class — no MonoBehaviour, no scene dependency.
/// </summary>
public static class AppState
{
    public static KioskPanel CurrentPanel = KioskPanel.Welcome;
    public static MenuCategory SelectedCategory;
    public static MenuItem SelectedItem;
    public static string SelectedSize = "";
    public static int SelectedQuantity = 1;
    public static List<CartItem> CartItems = new List<CartItem>();

    /// <summary>Sum of all line totals in the cart.</summary>
    public static float CartTotal()
    {
        float total = 0f;
        foreach (var ci in CartItems)
            total += ci.LineTotal;
        return total;
    }

    /// <summary>Clears all session data and returns to the Welcome panel state.</summary>
    public static void Reset()
    {
        CurrentPanel     = KioskPanel.Welcome;
        SelectedCategory = null;
        SelectedItem     = null;
        SelectedSize     = "";
        SelectedQuantity = 1;
        CartItems        = new List<CartItem>();
    }
}
