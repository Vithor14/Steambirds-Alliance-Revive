using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 1.40.0: the storage window does not move an item on a right-click, and the inventory scrap key (Rewired
// Inventory_Drop_All, action 33, "'" on the default bindings) only walks the plane cargo. While that window is open,
// a right-click moves the item into the first free slot of the other inventory, and the scrap key recycles junk in
// the storage instead of the plane cargo, by the same rules InventoryInput.Update uses on the cargo.
public static class StorageShortcuts
{
    private static ManualLogSource log;
    private static bool scrapOn;
    private static FieldInfo playerInputField;
    private static MethodInfo getButtonDown;
    private static MethodInfo trySwapAlt;
    private static UGUIStorage open;
    private static bool warned;

    public static void Apply(Harmony harmony, ManualLogSource logger, bool rightClick, bool scrapKey)
    {
        log = logger;
        scrapOn = scrapKey;
        if (!rightClick && !scrapKey)
        {
            logger.LogInfo("Storage shortcuts off.");
            return;
        }

        if (rightClick)
            Patch(harmony, AccessTools.Method(typeof(UGUIStorage), "OnCoreClick"), null, nameof(AfterStorageClick));

        bool scrapReady = false;
        if (scrapKey)
        {
            playerInputField = AccessTools.Field(typeof(InventoryInput), "playerInput");
            if (playerInputField != null)
                getButtonDown = playerInputField.FieldType.GetMethod("GetButtonDown", new[] { typeof(int) });
            trySwapAlt = AccessTools.Method(typeof(InventoryInput), "TryToSwapAltSlot");
            if (getButtonDown == null)
            {
                logger.LogWarning("Storage scrap key off: InventoryInput.playerInput.GetButtonDown was not found.");
            }
            else
            {
                // UGUIStorage.Init(leftMenu, storeId) and the base Init(leftMenu) share the name: pick the storage one.
                Patch(harmony, AccessTools.Method(typeof(UGUIStorage), "Init", new[] { typeof(UGUIGenericLeftMenu), typeof(string) }), null, nameof(AfterStorageInit));
                Patch(harmony, AccessTools.Method(typeof(UGUILeftMenuList), "PutSelfAway"), nameof(BeforePutAway), null);
                Patch(harmony, AccessTools.Method(typeof(InventoryInput), "Update"), nameof(BeforeInventoryUpdate), null);
                scrapReady = true;
            }
        }

        logger.LogInfo("Storage shortcuts: "
            + (rightClick ? "right-click moves an item" : "right-click off")
            + ", " + (scrapReady ? "scrap key recycles the storage" : "scrap key off") + ".");
    }

    private static void Patch(Harmony harmony, MethodInfo target, string prefix, string postfix)
    {
        string name = prefix ?? postfix;
        if (target == null)
        {
            log.LogWarning("Storage shortcuts " + name + " off: method not found.");
            return;
        }
        try
        {
            harmony.Patch(target,
                prefix: prefix != null ? new HarmonyMethod(typeof(StorageShortcuts), prefix) : null,
                postfix: postfix != null ? new HarmonyMethod(typeof(StorageShortcuts), postfix) : null);
        }
        catch (Exception e)
        {
            log.LogWarning("Storage shortcuts " + name + " off: " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void AfterStorageInit(UGUIStorage __instance)
    {
        open = __instance;
    }

    // Closing starts the slide-out. The window is gone for the scrap key from this moment, before it is destroyed.
    private static void BeforePutAway(UGUILeftMenuList __instance)
    {
        if (open != null && __instance == open)
            open = null;
    }

    // Right-click (UICoreClickType.Alternate). The storage screen ignores it; the left click still opens the menu.
    private static void AfterStorageClick(UGUIStorage __instance, UICoreControl obj, UICoreClickType clickType)
    {
        if (clickType != UICoreClickType.Alternate || __instance == null || obj == null) return;
        try
        {
            UnityEngine.RectTransform row = __instance.GetItemAtIndex(obj.Index);
            if (row == null) return;
            UGUIStorageListButtonItem button = row.GetComponent<UGUIStorageListButtonItem>();
            if (button == null || button.Item == null) return;
            MoveToOtherInventory(button);
        }
        catch (Exception e)
        {
            WarnOnce(e);
        }
    }

    // The menu entry "move to the other inventory": the first free cargo slot of the side this item is not on.
    private static void MoveToOtherInventory(UGUIStorageListButtonItem button)
    {
        StandardInventory source = button.Inventory;
        InventoryPosition sourcePos = button.Position;
        if (source == null || !sourcePos.IsValid || source.Get(sourcePos) == null || source.IsLocked(sourcePos)) return;

        PlayerRecord record = GameClient.Instance != null ? GameClient.Instance.GetLocalPlayerRecord() : null;
        if (record == null || record.currentPlaneRecord == null || record.playerData == null) return;
        StandardInventory plane = record.currentPlaneRecord.stdInv;
        StandardInventory storage = record.playerData.storageInv;
        if (plane == null || storage == null) return;
        StandardInventory dest = source == plane ? storage : plane;

        InventoryPosition free = dest.GetFirstFreeSpaceCargoSpace();
        if (!free.IsValid || dest.IsLocked(free)) return;

        if (PlayerHud.Instance != null && PlayerHud.Instance.ContextMenu != null && PlayerHud.Instance.ContextMenu.IsOpen)
            PlayerHud.Instance.ContextMenu.Close();

        GameClient.Instance.invTransport.Swap(source, sourcePos, dest, free);
        Audio.PlaySoundAndForget("Player Swap Item");
    }

    // While the storage window is open, the scrap key walks the storage. Returning false skips InventoryInput.Update,
    // so the same press does not also recycle the plane cargo. Equip hotkeys on that frame still run.
    private static bool BeforeInventoryUpdate(InventoryInput __instance)
    {
        if (!scrapOn || open == null) return true;
        bool taken = false;
        try
        {
            object player = playerInputField.GetValue(__instance);
            if (player == null) return true;
            // The scrap action sits on the Chill And Plane map. A menu can switch that map off, so the same key is
            // also read directly: "'" (KeyCode.Quote), which is the default binding of Dump all cargo.
            bool scrap = (bool)getButtonDown.Invoke(player, new object[] { RewiredActions.Inventory_Drop_All });
            if (!scrap && !Typing() && Input.GetKeyDown(KeyCode.Quote))
                scrap = true;
            if (!scrap)
                return true;
            taken = true;
            try { RunEquipKeys(__instance, player); }
            catch (Exception e) { WarnOnce(e); }
            ScrapStorage();
            return false;
        }
        catch (Exception e)
        {
            WarnOnce(e);
            return !taken;
        }
    }

    private static void RunEquipKeys(InventoryInput input, object player)
    {
        int[] ids = InventoryInput.cargoButtonInputSwapIds;
        for (int i = 0; i < ids.Length; i++)
        {
            if ((bool)getButtonDown.Invoke(player, new object[] { ids[i] }))
                input.EquipItemInCargoSlot(i);
        }
        if (trySwapAlt != null && (bool)getButtonDown.Invoke(player, new object[] { RewiredActions.Inventory_Swap_Alt_Weapon_Slot }))
            trySwapAlt.Invoke(input, new object[] { EquipmentSlot.MainGun });
    }

    // InventoryInput.Update's cargo pass, aimed at the storage. "Equipped" is what the plane has on, which is what the
    // cargo pass compares against. The storage itself keeps no equipped items.
    private static void ScrapStorage()
    {
        PlayerRecord record = GameClient.Instance != null ? GameClient.Instance.GetLocalPlayerRecord() : null;
        if (record == null || record.currentPlaneRecord == null || record.playerData == null) return;
        StandardInventory plane = record.currentPlaneRecord.stdInv;
        StandardInventory storage = record.playerData.storageInv;
        if (plane == null || storage == null) return;

        UnitScript planeUnit = UnitScript.localPlayerUnitScript;
        int count = 0;
        int reward = 0;
        var cargo = storage.Cargo;
        for (int j = 0; j < cargo.Count; j++)
        {
            InventoryItem item = cargo[j];
            // Tier 10 is the top of the normal range. It stays, even when the item's own rule would recycle it.
            if (item == null || item.dropTrashMode == ItemDropTrashMode.Never || item.favorite || item.GetTier() == 10)
                continue;

            int got = 0;
            if (item.dropTrashMode == ItemDropTrashMode.Always)
            {
                got = Trash(storage, j, item);
            }
            else
            {
                if (item.IsSpec() || item.IsElemental() || item.IsCrafted() || !item.slot.IsEquippable() || item.soulbound || item.used)
                    continue;
                if (planeUnit == null)
                    continue;
                if (!planeUnit.AllowsItemTag(item.tag))
                {
                    got = Trash(storage, j, item);
                }
                else if (plane.CompareToEquipped(item) >= 0)
                {
                    bool duplicate = false;
                    InventoryItem equipped;
                    if (plane.Equipped.TryGetValue(item.slot, out equipped) && equipped != null)
                        duplicate = item.defId == equipped.defId && item.condition <= equipped.condition;
                    if (!duplicate)
                    {
                        for (int k = 0; k < j; k++)
                        {
                            InventoryItem earlier = cargo[k];
                            if (earlier != null && item.defId == earlier.defId && item.condition <= earlier.condition)
                            {
                                duplicate = true;
                                break;
                            }
                        }
                    }
                    if (duplicate)
                        got = Trash(storage, j, item);
                }
                else
                {
                    got = Trash(storage, j, item);
                }
            }

            if (got > 0)
            {
                count++;
                reward += got;
            }
        }

        if (count > 0)
            Announce(record, count, reward);
    }

    private static int Trash(StandardInventory storage, int index, InventoryItem item)
    {
        InventoryPosition pos = new InventoryPosition(InventoryLocation.Cargo, index);
        if (storage.IsLocked(pos)) return 0;
        GameClient.Instance.TryRemovingItem(storage, pos, UnitScript.localPlayerUnitScript, GameServer.ItemDestination.Trash);
        return item.trashReward;
    }

    private static void Announce(PlayerRecord record, int count, int reward)
    {
        string currency = SBConfig.Instance.mulchConfig.mulchCurrency;
        string name = TextMachine.GetStoreCurrencyName(currency);
        int have = record.playerData.GetCurrency(currency);
        string text = string.Format(TextMachine.GetUI("notify_mulch_outcome"), count, reward, name, have + reward, name);
        GameClient.Instance.ClientReceiveText(text, GameClient.ClientTextType.ServerSays);
        if (UnitScript.localPlayerUnitScript != null)
            GameClient.Instance.TriggerInstantEffect(UnitScript.localPlayerUnitScript, "mulch_all");
        Audio.PlaySoundAndForget("Player Drop Item");
    }

    // A text field has the focus (the chat, a box). The apostrophe is a character for it.
    private static bool Typing()
    {
        EventSystem system = EventSystem.current;
        GameObject selected = system != null ? system.currentSelectedGameObject : null;
        if (selected == null) return false;
        InputField field = selected.GetComponent<InputField>();
        return field != null && field.isFocused;
    }

    private static void WarnOnce(Exception e)
    {
        if (warned) return;
        warned = true;
        log.LogWarning("Storage shortcuts failed: " + e.GetType().Name + " " + e.Message);
    }
}
