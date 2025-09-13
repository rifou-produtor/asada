using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Entities;
using CounterStrikeSharp.API.Modules.Utils;
using System.Drawing;
using System.Collections.Generic;

namespace PlayerGlowV2;

public class PlayerGlowV2 : BasePlugin
{
    public override string ModuleName => "Player Glow V2";
    public override string ModuleVersion => "1.0.0";
    public override string ModuleAuthor => "Gemini & JoaoDede";

    // This dictionary will store the glow entities for each player who is being glowed.
    // The key is the SteamID of the player being glowed.
    // The value is a list of the two props (relay and glow) that are following them.
    private readonly Dictionary<ulong, List<CBaseModelEntity>> _glowEntities = new();
    private ulong? _wallhackBeneficiary;

    public override void Load(bool hotReload)
    {
        Console.WriteLine("[PlayerGlowV2] Loading plugin...");
    }

    public override void Unload(bool hotReload)
    {
        Console.WriteLine("[PlayerGlowV2] Unloading plugin and cleaning up entities...");
        RemoveAllGlowEffects();
    }

    [ConsoleCommand("css_wh", "Toggles a wallhack effect for the player.")]
    public void OnGlowToggle(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || player.IsBot)
        {
            return;
        }

        // Case 1: The player is turning it off for themselves.
        if (_wallhackBeneficiary.HasValue && _wallhackBeneficiary.Value == player.SteamID)
        {
            RemoveAllGlowEffects();
            player.PrintToChat(" [PlayerGlowV2] Glow effect disabled.");
        }
        // Case 2: No one is using it, so this player is enabling it.
        else if (!_wallhackBeneficiary.HasValue)
        {
            _wallhackBeneficiary = player.SteamID;
            ApplyGlowToAllPlayers(player);
            player.PrintToChat(" [PlayerGlowV2] Glow effect enabled.");
        }
        // Case 3: Someone else is already using it.
        else
        {
            player.PrintToChat(" [PlayerGlowV2] Someone else is already using the glow effect.");
        }
    }

    [GameEventHandler]
    public HookResult OnRoundEnd(EventRoundEnd @event, GameEventInfo info)
    {
        // Clean up entities at the end of the round to prevent clutter.
        RemoveAllGlowEffects();
        return HookResult.Continue;
    }

    [GameEventHandler]
    public HookResult OnRoundStart(EventRoundStart @event, GameEventInfo info)
    {
        // Re-apply the glow effect at the start of the new round if someone had it.
        if (_wallhackBeneficiary.HasValue)
        {
            var beneficiary = Utilities.GetPlayers().FirstOrDefault(p => p.SteamID == _wallhackBeneficiary.Value);
            if (beneficiary != null && beneficiary.IsValid)
            {
                ApplyGlowToAllPlayers(beneficiary);
            }
        }
        return HookResult.Continue;
    }

    private void ApplyGlowToAllPlayers(CCSPlayerController beneficiary)
    {
        var players = Utilities.GetPlayers();
        foreach (var player in players)
        {
            // Don't make the beneficiary glow for themselves.
            if (player == null || !player.IsValid || player.SteamID == beneficiary.SteamID)
            {
                continue;
            }
            CreateGlowEntitiesForPlayer(player, beneficiary.TeamNum);
        }
    }

    private void CreateGlowEntitiesForPlayer(CCSPlayerController player, byte beneficiaryTeam)
    {
        if (player.PlayerPawn.Value == null) return;

        var pawn = player.PlayerPawn.Value;
        string? modelName = pawn.CBodyComponent?.SceneNode?.GetSkeletonInstance()?.ModelState.ModelName;
        if (string.IsNullOrEmpty(modelName)) return;

        // Determine glow color based on whether they are an enemy or teammate to the beneficiary.
        Color glowColor = player.TeamNum == beneficiaryTeam ? Color.Green : Color.Red;

        var modelRelay = Utilities.CreateEntityByName<CBaseModelEntity>("prop_dynamic");
        var modelGlow = Utilities.CreateEntityByName<CBaseModelEntity>("prop_dynamic");

        if (modelRelay == null || modelGlow == null)
        {
            Console.WriteLine($"[PlayerGlowV2] ERROR: Failed to create prop_dynamic entities for {player.PlayerName}.");
            return;
        }

        // Setup the invisible relay prop
        modelRelay.SetModel(modelName);
        modelRelay.Spawnflags = 256u; // SF_DYNAMICPROP_NO_VPHYSICS
        modelRelay.RenderMode = RenderMode_t.kRenderNone;
        modelRelay.DispatchSpawn();

        // Setup the visible glow prop
        modelGlow.SetModel(modelName);
        modelGlow.Spawnflags = 256u; // SF_DYNAMICPROP_NO_VPHYSICS
        modelGlow.DispatchSpawn();

        // Apply the glow effect
        modelGlow.Glow.GlowColorOverride = glowColor;
        modelGlow.Glow.GlowRange = 5000;
        modelGlow.Glow.GlowTeam = beneficiaryTeam; // Only the beneficiary's team can see it.
        modelGlow.Glow.GlowType = 3; // Solid glow.
        modelGlow.Glow.GlowRangeMin = 0;
        modelGlow.Glow.Glowing = true;

        // Create the follow chain
        modelRelay.AcceptInput("FollowEntity", pawn, modelRelay, "!activator", 0);
        modelGlow.AcceptInput("FollowEntity", modelRelay, modelGlow, "!activator", 0);

        // Store the entities so we can clean them up later.
        _glowEntities[player.SteamID] = new List<CBaseModelEntity> { modelRelay, modelGlow };
    }

    private void RemoveAllGlowEffects()
    {
        foreach (var entry in _glowEntities)
        {
            foreach (var entity in entry.Value)
            {
                if (entity.IsValid)
                {
                    entity.Remove();
                }
            }
        }
        _glowEntities.Clear();
        _wallhackBeneficiary = null;
    }
}
