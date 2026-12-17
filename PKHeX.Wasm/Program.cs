using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using PKHeX.Core;

namespace PKHeX.Wasm;

public partial class Program
{
    private static SaveFile? CurrentSave;

    public static void Main(string[] args)
    {
        Console.WriteLine("PKHeX.Core WASM inicializado.");
    }

    [JSExport]
    public static bool LoadSave(byte[] data, string fileName)
    {
        var sav = SaveUtil.GetVariantSAV(data, fileName);
        if (sav is null)
            return false;

        CurrentSave = sav;
        return true;
    }

    [JSExport]
    public static string GetSaveInfo()
    {
        if (CurrentSave is null)
            return "{}";

        var info = new
        {
            Game = CurrentSave.Version.ToString(),
            Generation = CurrentSave.Generation,
            TrainerName = CurrentSave.OT,
            TID = CurrentSave.TID16,
            SID = CurrentSave.SID16,
            BoxCount = CurrentSave.BoxCount,
            BoxSlotCount = CurrentSave.BoxSlotCount,
            Money = CurrentSave.Money
        };

        return JsonSerializer.Serialize(info);
    }

    [JSExport]
    public static string GetBoxPokemon(int box)
    {
        if (CurrentSave is null || box < 0 || box >= CurrentSave.BoxCount)
            return "[]";

        var list = new List<object>();
        int slots = CurrentSave.BoxSlotCount;

        for (int slot = 0; slot < slots; slot++)
        {
            var pk = CurrentSave.GetBoxSlotAtIndex(box, slot);
            if (pk.Species == 0)
            {
                list.Add(new { Slot = slot, Empty = true });
                continue;
            }

            var la = new LegalityAnalysis(pk);
            list.Add(new
            {
                Slot = slot,
                Empty = false,
                Species = pk.Species,
                SpeciesName = SpeciesName.GetSpeciesName(pk.Species, 2),
                Nickname = pk.Nickname,
                Level = pk.CurrentLevel,
                IsShiny = pk.IsShiny,
                HeldItem = pk.HeldItem,
                Ability = pk.Ability,
                Nature = pk.Nature,
                Valid = la.Valid,
                Showdown = ShowdownParsing.GetShowdownText(pk)
            });
        }

        return JsonSerializer.Serialize(list);
    }

    [JSExport]
    public static byte[] GetBoxSlotBytes(int box, int slot)
    {
        if (CurrentSave is null)
            return Array.Empty<byte>();

        var pk = CurrentSave.GetBoxSlotAtIndex(box, slot);
        return pk.DecryptedPartyData;
    }

    [JSExport]
    public static bool SetBoxSlotFromShowdown(int box, int slot, string showdownText)
    {
        if (CurrentSave is null)
            return false;

        var set = new ShowdownSet(showdownText);
        var template = EntityBlank.GetBlank(CurrentSave);
        var pk = AutoLegalityWrapper.GenerateFromSet(CurrentSave, set, template);
        if (pk is null)
            return false;

        CurrentSave.SetBoxSlotAtIndex(pk, box, slot);
        return true;
    }

    [JSExport]
    public static string CheckPokemonLegality(int box, int slot)
    {
        if (CurrentSave is null)
            return "Nenhum save carregado.";

        var pk = CurrentSave.GetBoxSlotAtIndex(box, slot);
        if (pk.Species == 0)
            return "Slot vazio.";

        var la = new LegalityAnalysis(pk);
        return la.Report();
    }

    [JSExport]
    public static byte[] ExportSave()
    {
        if (CurrentSave is null)
            return Array.Empty<byte>();

        return CurrentSave.Write().ToArray();
    }
}

internal static class AutoLegalityWrapper
{
    public static PKM? GenerateFromSet(SaveFile sav, ShowdownSet set, PKM blank)
    {
        blank.ApplySetDetails(set);
        var encounters = EncounterMovesetGenerator.GenerateEncounters(blank, sav, set.Moves);
        foreach (var enc in encounters)
        {
            var criteria = EncounterCriteria.GetCriteria(set, enc);
            var pk = enc.ConvertToPKM(sav, criteria);
            pk.ApplySetDetails(set);
            var la = new LegalityAnalysis(pk);
            if (la.Valid)
                return pk;
        }
        return blank;
    }
}
