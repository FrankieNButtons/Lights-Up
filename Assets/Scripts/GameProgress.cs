using System;
using UnityEngine;

public static class GameProgress
{
    private const string CreditsKey = "LightsUp_Credits";
    private const string TorchesKey = "LightsUp_Torches";
    private const string PendingEnergyKey = "LightsUp_PendingEnergyDrinks";
    private const string PickaxeOwnedKey = "LightsUp_PickaxeOwnedMask";
    private const string PickaxeCurrentKey = "LightsUp_PickaxeCurrent";
    private const string LastDateKey = "LightsUp_LastLaunchDate";

    private static bool _loaded;

    public static int Credits { get; private set; }
    public static int Torches { get; private set; }
    public static int PendingEnergyDrinks { get; private set; }
    public static int PickaxeOwnedMask { get; private set; }
    public static int CurrentPickaxe { get; private set; }

    public static void Load()
    {
        if (_loaded)
            return;

        Credits = Mathf.Max(0, PlayerPrefs.GetInt(CreditsKey, 0));
        Torches = Mathf.Max(0, PlayerPrefs.GetInt(TorchesKey, 100));
        PendingEnergyDrinks = Mathf.Max(0, PlayerPrefs.GetInt(PendingEnergyKey, 0));
        PickaxeOwnedMask = PlayerPrefs.GetInt(PickaxeOwnedKey, 1);
        CurrentPickaxe = PlayerPrefs.GetInt(PickaxeCurrentKey, 0);

        string lastDate = PlayerPrefs.GetString(LastDateKey, string.Empty);
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        bool isNewDay = !string.IsNullOrEmpty(lastDate) && lastDate != today;
        bool isFirstLaunch = string.IsNullOrEmpty(lastDate);

        if (isNewDay)
        {
            Credits = Mathf.RoundToInt(Credits * 1.02f);
            Torches = 100;
            ResetPickaxeState();
        }

        if (isFirstLaunch)
        {
            Torches = 100;
            ResetPickaxeState();
        }

        EnsureWoodOwned();
        if ((PickaxeOwnedMask & (1 << CurrentPickaxe)) == 0)
            CurrentPickaxe = 0;

        PlayerPrefs.SetString(LastDateKey, today);
        Save();
        _loaded = true;
    }

    public static void Save()
    {
        PlayerPrefs.SetInt(CreditsKey, Credits);
        PlayerPrefs.SetInt(TorchesKey, Torches);
        PlayerPrefs.SetInt(PendingEnergyKey, PendingEnergyDrinks);
        PlayerPrefs.SetInt(PickaxeOwnedKey, PickaxeOwnedMask);
        PlayerPrefs.SetInt(PickaxeCurrentKey, CurrentPickaxe);
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        Credits = 0;
        Torches = 100;
        PendingEnergyDrinks = 0;
        ResetPickaxeState();
        PlayerPrefs.SetString(LastDateKey, DateTime.Now.ToString("yyyy-MM-dd"));
        Save();
    }

    public static void SetCredits(int credits)
    {
        Credits = Mathf.Max(0, credits);
        Save();
    }

    public static void SetTorches(int torches)
    {
        Torches = Mathf.Max(0, torches);
        Save();
    }

    public static void SetPendingEnergyDrinks(int count)
    {
        PendingEnergyDrinks = Mathf.Max(0, count);
        Save();
    }

    public static void SetPickaxeOwnedMask(int mask)
    {
        PickaxeOwnedMask = mask;
        EnsureWoodOwned();
        Save();
    }

    public static void SetCurrentPickaxe(int tier)
    {
        CurrentPickaxe = Mathf.Clamp(tier, 0, 4);
        EnsureWoodOwned();
        if ((PickaxeOwnedMask & (1 << CurrentPickaxe)) == 0)
            CurrentPickaxe = 0;
        Save();
    }

    private static void ResetPickaxeState()
    {
        PickaxeOwnedMask = 1;
        CurrentPickaxe = 0;
    }

    private static void EnsureWoodOwned()
    {
        PickaxeOwnedMask |= 1;
    }
}
