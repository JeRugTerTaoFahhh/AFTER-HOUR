# Campaign rule checks

Run `dotnet run --project Tools/Tests/CampaignRules.Tests.csproj` from the project root (.NET 10 SDK).

The suite executes production `CampaignRules.cs` and `BuildingLayout.cs`. Minimal Unity attribute/ScriptableObject stubs allow the data-only layout code to run outside the engine. They live outside Assets and are not imported into Unity.

376 assertions cover all 54 power/port combinations (exactly one solution), floor/key/stage gates, checkpoint JSON field round trips and corrupt/inconsistent states, room accessibility from the prompt, door coordinates inside their room boundaries, 102m longitudinal scale and floor elevations.

This does not simulate PhysX, NavMesh, microphone hardware, uGUI rendering or a Unity player build. Use Validate Open Campaign and the manual acceptance checklist for those.
