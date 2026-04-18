using System;

[Serializable]
public class CartItem
{
    public MenuItem item;
    public string size;       // size label string, e.g. "M", "L", "XL"
    public int quantity;
    public float unitPrice;

    /// <summary>Total price for this line (unitPrice * quantity).</summary>
    public float LineTotal => unitPrice * quantity;

    public CartItem(MenuItem item, string size, float unitPrice, int quantity = 1)
    {
        this.item      = item;
        this.size      = size;
        this.unitPrice = unitPrice;
        this.quantity  = quantity;
    }

    public override string ToString()
    {
        return $"{item.itemName} ({size}) x{quantity} \u2014 \u20ac{unitPrice:F2} each";
    }
}
