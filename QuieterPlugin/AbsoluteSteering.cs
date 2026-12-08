using System;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

// 1.34.0: absolute steering for every plane, a choice of the player (BepInEx config: Controls > AbsoluteSteering, and a key that
// switches it while flying, Controls > AbsoluteSteeringKey).
//
// The client has two steering modes (enum SteerType): Relative (left and right turn the plane from where its nose points) and
// Absolute (the plane turns toward the direction the stick or the keys point on the map). Its one switch is
// PlayerUnitController.GetActiveSteerType, which only returns the steeringType of the plane's UnitConfig: walkerClassPlane is
// Absolute, playerPlane (Ol' Faithful, Duster, Wizard), assaultClassPlane, medicClassPlane, rapierClassPlane and tankClassPlane are
// Relative. Every one of those Relative templates also carries a movementTuningAbsolute with minSteering 1 (the plane keeps flying,
// it never hovers like the walker), and the client re-tunes the plane and swaps its input maps whenever that switch changes
// (PlayerUnitController.InputMovementDesktop, InputManager.ActiveSteerType). The final build has no menu entry that changes it: the
// options menu only marks which control list is the current one (UGUIOptionsMenu.GetActiveLocalPlaneSteeringTypeResolved).
// This answers Absolute from those two methods while the option is on. Planes that are Absolute already are left alone.
// Movement is the client's own, so the server needs nothing.
public static class AbsoluteSteering
{
    private const int Relative = 0;
    private const int Absolute = 1;

    private static ManualLogSource log;
    private static ConfigEntry<bool> option;
    private static KeyCode key;

    public static void Apply(Harmony harmony, ManualLogSource logger, ConfigEntry<bool> absoluteSteering, KeyCode toggleKey)
    {
        log = logger;
        option = absoluteSteering;
        key = toggleKey;

        MethodInfo active = AccessTools.Method(typeof(PlayerUnitController), "GetActiveSteerType");
        MethodInfo menu = AccessTools.Method(typeof(UGUIOptionsMenu), "GetActiveLocalPlaneSteeringTypeResolved");
        if (active == null)
        {
            log.LogWarning("Absolute steering off: PlayerUnitController.GetActiveSteerType was not found.");
            return;
        }
        try
        {
            var postfix = new HarmonyMethod(typeof(AbsoluteSteering), nameof(AfterSteerType));
            harmony.Patch(active, postfix: postfix);
            if (menu != null)
                harmony.Patch(menu, postfix: postfix);
            else
                log.LogWarning("Absolute steering: the options menu will not mark the current control list (method not found).");
            log.LogInfo("Absolute steering " + (option.Value ? "on" : "off") +
                (key != KeyCode.None ? " (" + key + " switches it)." : "."));
        }
        catch (Exception e)
        {
            log.LogWarning("Absolute steering off: " + e.GetType().Name + " " + e.Message);
        }
    }

    // Called every frame from the plugin. The key flips the option and the BepInEx config saves it.
    public static void Tick()
    {
        if (option == null || key == KeyCode.None) return;
        try
        {
            if (!Input.GetKeyDown(key) || IsTyping()) return;
            option.Value = !option.Value;
            log.LogInfo("Absolute steering " + (option.Value ? "on" : "off") + ".");
        }
        catch (Exception e)
        {
            log.LogWarning("Absolute steering key: " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void AfterSteerType(ref SteerType __result)
    {
        if (option != null && option.Value && (int)__result == Relative)
            __result = (SteerType)Absolute;
    }

    // A text field has the focus (the chat, a popup): the key is a letter for it.
    private static bool IsTyping()
    {
        EventSystem system = EventSystem.current;
        GameObject selected = system != null ? system.currentSelectedGameObject : null;
        if (selected == null) return false;
        foreach (Component component in selected.GetComponents<Component>())
            if (component != null && component.GetType().Name.IndexOf("InputField", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}
