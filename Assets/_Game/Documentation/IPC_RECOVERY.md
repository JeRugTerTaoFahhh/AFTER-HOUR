# Unity IPC recovery

The original Apply method ended with EditorUtility.DisplayDialog. If called synchronously through IPC, that waits for a person to click OK. Timeout does not mean the scene mutation failed. Never rerun a timed-out mutation before inspecting its result.

## Disk inspection on 2026-11-22

Saved `Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity` contains one Physical Stairwell root, four Landing F2/F3/F4/F5 objects, one Continuous Building Navigation object and no legacy Stair transition markers. ContinuousStairs.asset exists. This is saved-file evidence only, not proof of runtime movement or valid navigation routes.

## Recover

1. Focus Unity and inspect for modal dialogs. Close the completed-overhaul/already-applied OK dialog, or respond appropriately to a save prompt. Do not terminate Unity or rerun Apply while a dialog or bake is pending.
2. Allow scripts to compile. Inspect Console before entering Play Mode.
3. Through C# evaluation, return `AfterHours.Editor.CampaignOverhaul.InspectOpenCampaign()`.
4. Inspect applying/phase, scenePath, dirty, stairwells, landings, landingDoors, navigationSurfaces, bakedSurfaces and legacyTravelMarkers. Expected upgraded geometry: 1/4/4, one baked continuous surface, zero travel markers.
5. If those already exist, do not apply again. Save the current scene if intended changes remain dirty, then test Play Mode.

For a scene that genuinely needs its first upgrade, `AfterHours.Editor.CampaignOverhaul.ApplyAutomated()` is the non-modal entry point. It explicitly saves the named campaign scene before taking its backup, never opens a result dialog, refuses concurrent calls and does not duplicate an existing stairwell. Status is written to `Assets/_Game/Documentation/OverhaulOperationStatus.json` at major steps.

A timeout during Baking navigation can still be an active native bake. Poll the status file/read-only inspection only when the Editor is responsive. Do not launch another mutation against it. Neither InspectOpenCampaign nor the status file constitutes Play Mode QA.
