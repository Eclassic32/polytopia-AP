using BepInEx.Logging;
using HarmonyLib;
using PolytopiaBackendBase.Common;
using PolytopiaBackendBase.Game;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;
// using static ScreenBase_UI2;

namespace PolytopiaArchipelagoMW;
public static class Main
{
    public static ManualLogSource logger = new("apmw: Main");

    public static void Load(ManualLogSource logger)
    {
        Harmony.CreateAndPatchAll(typeof(Main));

        Main.logger = logger;
        // Archipelago.isConnectedToArchipelago = true; // TODO: Implement actual connection check to Archipelago server
        logger.LogInfo("Archipelago Mod Loaded");
    }

    // Pick Your Tribe - Hiding not playable tribes in Archipelago
    [HarmonyPostfix]
    [HarmonyPatch(typeof(TribePickerScreen_UI2), nameof(TribePickerScreen_UI2.RunLayout))]
    private static void TribePickerScreen_UI2_RunLayout_Postfix(TribePickerScreen_UI2 __instance, ScreenSize screenSize)
    {
        if (!Archipelago.IsConnected) { return; }
        logger.LogInfo($"TribePickerScreen_UI2.RunLayout called");

        Archipelago.SetClientState(ArchipelagoClientState.ClientReady);
        TribeType[] playableTribes = Archipelago.SlotData.GetPlayableTribes();
        TribeType[] receivedTribes = Archipelago.GetReceivedTribes();
        
        foreach (TribeType tribe in Archipelago.APTribeOrder)
        {
            
            UIRoundButton_UI2 btn = __instance.tribeButtons[tribe];

            if (!playableTribes.Contains(tribe))
            {
                btn.enabled = false;
                btn.gameObject.SetActive(false);
                logger.LogInfo($"↪ Tribe {tribe} is not playable in Archipelago.");
            }

            if (!receivedTribes.Contains(tribe))
            {
                btn.bg.color = UIConstants.COLOR_DELETE;
                logger.LogInfo($"↪ Tribe {tribe} is not received in Archipelago.");
            }
        }
    }
        

    // Disabling Tribes Not Received in Archipelago
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameSettings), nameof(GameSettings.IsTribeEnabled))]
    private static void GameSettings_IsTribeEnabled_Postfix(GameSettings __instance, TribeType tribeType, ref bool __result)
    {
        if (!Archipelago.IsConnected) { return; }
        __result = Archipelago.GetReceivedTribes().Contains(tribeType) && __result;

        // logger.LogInfo($"PlayableTribes: {string.Join(", ", Archipelago.GetPlayableTribes())}");
        // logger.LogInfo($"EnabledTribes: {string.Join(", ", Archipelago.GetEnabledTribes())}");
        // logger.LogInfo($"GameSettings.IsTribeEnabled called for tribe: {tribeType}. Result: {__result}");
    }

    // Triggers on Enabling/Disabling tribe
    private static void SelectTribePopup_HideDisableBtn(SelectTribePopup __instance, Vector2? origin)
    {
        int idx = __instance.tribeData.idx;
        logger.LogInfo($"SelectTribePopup.Show called for tribe: {idx} ({(TribeType)idx}).");

        if (!Archipelago.IsConnected || Archipelago.GetReceivedTribes().Contains((TribeType)idx)) { return; }

        logger.LogInfo($"↪ Tribe {(TribeType)idx} is missing in Archipelago.");
        UIToggleButton disableButton = __instance.disableButton;
        disableButton.enabled = false;
        disableButton.gameObject.SetActive(false);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SelectTribePopup), nameof(SelectTribePopup.Show), new Type[] {})]
    private static void SelectTribePopup_Show_Postfix(SelectTribePopup __instance)
        => SelectTribePopup_HideDisableBtn(__instance, null);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SelectTribePopup), nameof(SelectTribePopup.Show), new Type[] { typeof(Vector2) })]
    private static void SelectTribePopup_ShowV2_Postfix(SelectTribePopup __instance, Vector2 origin)
        => SelectTribePopup_HideDisableBtn(__instance, origin);

    private static GameState? gameState;

    // Game Over Screen - Logging Final Score and Winner
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.MatchEnded))]
    private static void GameManager_MatchEnded_Postfix(bool localPlayerIsWinner, ScoreDetails scoreDetails, uint winnerId)
    {
        logger.LogInfo("GameManager.MatchEnded called.");
        if (gameState == null) {
            logger.LogWarning("GameState is not found");
            return; 
        }
        
        PlayerState player = gameState.GetFirstHumanPlayer();
        int totalScore = scoreDetails.totalScore;
        int totalScoreBonus = scoreDetails.TotalScoreIncludingBonus;
        
        logger.LogInfo($"↪ Total Score (Raw): {totalScore}");
        logger.LogInfo($"↪ Total Score with Bonus: {totalScoreBonus}");

        int score_K = totalScoreBonus/1000; 
        Archipelago.SendScoreLocation(player.tribe, score_K, localPlayerIsWinner);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.OnLevelLoaded))]
    private static void GameManager_OnLevelLoaded_Postfix(GameManager __instance)
    {
        logger.LogInfo("GameManager.OnLevelLoaded called.");
        Archipelago.SetClientState(ArchipelagoClientState.ClientPlaying);
        
        gameState = __instance.client.GameState;
    }

    // Called on actuall UI Score update 
    [HarmonyPrefix]
    [HarmonyPatch(typeof(ScoreContainer), nameof(ScoreContainer.UpdateText))]
    private static void ScoreContainer_UpdateText_Prefix(ScoreContainer __instance)
    {
        if (!Archipelago.IsConnected || !Archipelago.SlotData.SendScoreChecksImmediately) { return; }
        if (gameState == null) {
            logger.LogWarning("GameState is not found");
            return; 
        }
        
        PlayerState player = gameState.GetFirstHumanPlayer();
        TribeType tribe = player.tribe;
        float score = __instance.score;
        int score_K = (int)score/1000;

        Archipelago.SendScoreLocation(tribe, score_K, false);
    }

}
