namespace LocalSpt5Esp;

internal static class HudLayerRules {
 internal static bool InventoryOpen(string? screen,bool inventoryVisible)=>inventoryVisible||screen is "Inventory" or "ScavInventory" or "TransferItemsInRaid";
 internal static bool Visible(bool topmost,bool inventoryOpen,bool editing)=>!editing&&(!inventoryOpen||topmost);
 internal static IEnumerable<T> Ordered<T>(IEnumerable<T> windows,Func<T,bool> topmost,Func<T,int> layer,Func<T,bool>? picture=null)=>windows.OrderBy(topmost).ThenBy(layer).ThenBy(window=>picture?.Invoke(window)==true?0:1);
}
