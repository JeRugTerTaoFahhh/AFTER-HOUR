# AFTER HOURS — รายงานซ่อม Level Geometry และ Night Lighting

วันที่: 22 พฤศจิกายน 2026

## สถานะที่ยืนยันได้

แก้ไฟล์โค้ดในโปรเจกต์จริงแล้ว คอมไพล์ Runtime 24 ไฟล์และ Editor 5 ไฟล์ผ่าน โดยถือ Warning เป็น Error และชุดทดสอบกติกา/Checkpoint ผ่าน **457 assertions**

**ยังไม่ได้ Apply การซ่อมลงฉากที่บันทึกอยู่ ยังไม่ได้อบ NavMesh ใหม่ และยังไม่ได้ทดสอบ Play Mode** การเปลี่ยนตำแหน่งกุญแจ โน้ต วัสดุ แสง และโครงสร้างในฉากอยู่ในเครื่องมือ Editor ที่พร้อมเรียกใช้ ไม่ใช่ผลที่นำไปใช้กับฉากแล้ว

Unity CLI พบปัญหา `STATUS_DESCRIPTOR_UNREADABLE`: อ่านไฟล์ค้นหา Editor ของโปรเจกต์ไม่ได้เนื่องจากสิทธิ์ sandbox แม้มีโปรเซส Unity ทำงานอยู่ คำสั่ง Console จึงรายงาน `EDITOR_NOT_RUNNING` ไม่สามารถตรวจ Console หรือสั่ง Play Mode ผ่านช่องทางนี้ได้ ไม่มีการขอเพิ่มสิทธิ์หรือส่ง Log ออกไป

## Backup

`Backups/BeforeLevelRepair_20261122_102147987.zip`

ตรวจแล้วว่ามีฉากเดิม, research_notice.asset และ CampaignOverhaul.cs รวมอยู่ด้วย โครงสร้างใน ZIP ใช้ `_Game/` เป็นรากย่อยของ `Assets/`: หากย้อนงาน ให้คืน `_Game/` ไปที่ `Assets/_Game/` และคืน `Tools/` ไปที่ `Tools/` หลังปิด Editor เพื่อป้องกันไฟล์ค้างในหน่วยความจำ

เมื่อเรียกเครื่องมือซ่อม จะสำรองฉากและโน้ตอีกครั้งใน `Backups/BeforeTechnicalRepair_*.unity` และไฟล์ `.research_notice.asset` ก่อนแก้ มี Undo สำหรับการแก้ใน Editor และคง NavMesh asset เดิมไว้

## Files Modified

| ไฟล์ | สิ่งที่แก้ |
|---|---|
| `Assets/_Game/Scripts/Editor/CampaignOverhaul.cs` | แก้ตัวสร้างขั้นบันไดจากกล่องทึบสูงสะสมเป็นขั้นหนาหนึ่ง riser โดยคงระดับด้านบน |
| `Assets/_Game/Scripts/Editor/FullGameBuilder.cs` | ตำแหน่ง/วัสดุกุญแจและคำใบ้สำหรับการสร้างในอนาคต แบ่งพื้นและเพดานโถงไม่ให้ซ้อนกับห้องพักอาจารย์เล็ก |
| `Assets/_Game/Scripts/Campaign/CampaignDirector.cs` | สถานะ ResearchNoteRead, ProfessorKeyDiscovered, ProfessorKeyCollected ใช้ ledger เดิม; ป้องกันเก็บกุญแจข้ามการอ่านโน้ต |
| `Assets/_Game/Scripts/Campaign/CampaignRules.cs` | เงื่อนไขค้นพบกุญแจที่ทดสอบแยกได้ |
| `Assets/_Game/Scripts/Interaction/SliceInteractable.cs` | เพิ่ม CanInteract แบบค่าเริ่มต้นอนุญาต เพื่อรักษา interaction อื่น |
| `Assets/_Game/Scripts/Interaction/CampaignInteractable.cs` | ไม่เสนอ interaction และไม่รับ Use ของกุญแจก่อนอ่านโน้ต |
| `Assets/_Game/Scripts/Player/SlicePlayer.cs` | ใช้ CanInteract ก่อนแสดง Prompt; บันทึกการค้นพบเมื่อเล็งเห็นกุญแจจริงหลังอ่านโน้ต |
| `Assets/_Game/Scripts/HorrorEvents/HorrorEventManager.cs` | ให้ไฟบรรยากาศคืนการควบคุมก่อน Story Event; จดจำไฟที่ดับถาวรจาก H01 |
| `Assets/_Game/Scripts/Core/FloorVisibility.cs` | ป้องกันไฟ H01 กลับมาติดเมื่อสลับชั้นหรือโหลดสถานะ |
| `Tools/Tests/Program.cs` | เพิ่มกรณีกุญแจ/การอ่านโน้ต/สถานะค้นพบ/Inventory หลัง checkpoint round trip |
| `OVERHAUL_STATUS.md` และสำเนาใน `Assets/_Game/Documentation/` | เพิ่มสถานะงานรอบนี้และตำแหน่งรายงาน |

ไฟล์ใหม่:

- `Assets/_Game/Scripts/Editor/CampaignLevelRepair.cs` — ซ่อมฉากเดิม, อบ NavMesh, ตรวจ Collider/Geometry/Gates แบบไม่มีหน้าต่างยืนยันปิดกั้น IPC
- `Assets/_Game/Scripts/HorrorEvents/NightLighting.cs` — ไฟผิดปกติเฉพาะจุด มีระยะพักและ Reduced Flashing
- `Tools/InspectLevelSnapshot.ps1` — อ่านฉากแบบ read-only; ตรวจ hash ว่าไม่ได้แก้ฉาก
- `Assets/_Game/Documentation/LevelSnapshotAudit.json` — ผลตรวจฉากที่บันทึกอยู่จริงก่อน Apply
- `Assets/_Game/Documentation/LEVEL_REPAIR_REPORT.md` — รายงานนี้

## Scenes Modified

**ไม่มีไฟล์ฉากถูกแก้ในรอบนี้** ฉากเป้าหมายคือ:

`Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity`

SHA-256 ก่อนและหลังงานตรงกัน:

`557A246C7A050FB0F97558AF5D9236F7CAF766A1C07C6613E1FA99D24A4412DC`

## Staircase Issues Found and Fixed

ผลอ่าน BoxCollider ที่บันทึกอยู่ในฉาก:

- พบ 60 ขั้น ความหนาขั้นประมาณ 0.18–1.80 เมตร เพราะใช้กล่องสูงสะสมจากฐานของแต่ละ flight
- ระยะเหนือศีรษะต่ำสุดตามแนวกึ่งกลางขั้น **1.80 เมตร** พบ 8 จุดตัวอย่างต่ำกว่า 2.10 เมตร
- ตัวอย่างจุดเท้า: `(-39.600, 1.800, -22.350)` และ `(-36.100, 3.600, -19.650)` สิ่งขวางคือ `Step up A/B` ของช่วงด้านบน
- รอยต่อใต้ผนังด้านใต้ของชานพักอยู่ห่างกันประมาณ 0.02 เมตร ที่ระดับชานพัก 1.8, 5.4 และ 9.0 เมตร

แก้ตัวสร้างบันไดแล้ว เครื่องมือซ่อมฉากจะเปลี่ยนความหนาขั้นเดิมเป็นหนึ่ง riser โดยเก็บระดับบนของแต่ละขั้นไว้ ระยะห่างระหว่าง flight ที่ซ้อนกันตามรูปทรงนี้คำนวณได้ประมาณ 3.42 เมตรสำหรับ riser 0.18 เมตร; **ยังไม่ใช่ผลวัดหลังซ่อมใน PhysX**

เครื่องมือยังปิดฐาน/หลังคาช่องบันไดและด้านตะวันออกช่วงท้าย เพิ่มราวเฉพาะขอบที่ขาด และต่อชานพักเข้าผนังด้านใต้ ตรวจราวเดิมก่อนเพิ่มราวด้านใน คงประตูทางออกทุกชั้นไว้

ตั้ง CharacterController ใน Editor เป็นสูง 1.8, center 0.9, Step Offset 0.25, Slope Limit 45, Min Move Distance 0 และ Skin Width อย่างน้อย 0.03 เมตร ไม่มีการเพิ่ม Teleport สำหรับบันไดและไม่มีการปิด Collision เพดานทั้งหมด

## Key Placement Changes

เงื่อนไข Runtime ที่แก้แล้ว:

- ต้องมี `research_notice` ใน Collected จึงแสดง Prompt และใช้กุญแจได้ ไม่อาศัยเลข Stage เพียงอย่างเดียว
- Use และ Pickup ตรวจเงื่อนไขซ้ำ จึงเรียกเก็บกุญแจข้าม Prompt ไม่ได้
- การค้นพบใช้ `professor_key_discovered` ใน ledger เดิม เก็บ/อ่านด้วย checkpoint format version 1 เดิม
- ผู้เล่นต้องเล็งเห็นกุญแจภายในระยะ interaction เดิม 2.5 เมตร จึงบันทึกการค้นพบ ไม่มี Objective Marker ใหม่

การแก้ตำแหน่งในฉากที่รอ Apply:

- กุญแจยังอยู่หน้าภาคไฟฟ้าชั้น 5 ใต้ขอบด้านหน้าของ **Key shelf เดิม** ประมาณ `(-18.5, 11.5605, -19.9)`
- ใช้วัสดุด้านสีโลหะหม่น ไม่มี emission ไม่มีการเปิด/ปิด Renderer ตามการอ่านโน้ต จึงไม่มี Pop-in
- โน้ตบอกให้ตรวจใต้ขอบชั้นใต้ป้าย ELECTRICAL DEPARTMENT และก้มมอง ไม่มีการเพิ่มโต๊ะ เอกสาร หรือ Props
- Validator ตรวจ ray จากระดับสายตาขณะย่อหลายตำแหน่ง เพื่อหาว่ายังมีทางเล็งเก็บกุญแจโดยไม่ถูกชั้นบังทั้งหมด

## Geometry Problems Found

| จุด | หลักฐาน/สถานะ |
|---|---|
| ขั้นบันไดทับระยะเหนือศีรษะ | ยืนยันจาก BoxCollider ที่อ่านได้ในฉาก |
| ชานพักกับผนังด้านใต้ห่าง 2 ซม. | ยืนยัน 3 ชานพักจาก bounds ในฉาก |
| พื้นและเพดานโถงซ้อนกับ slab ของห้องพักอาจารย์เล็ก | ยืนยัน 6 คู่ บนชั้น 2/3/5 คู่ละประมาณ 6.589 ตร.ม. ทำให้มีพื้นผิว coplanar ซ้อน |
| ปลายผนังหน้าห้องพักอาจารย์เล็กฝั่งตะวันตกไม่ถึงขอบโถง | พบจากตำแหน่งตัวสร้างเดิม ช่องกว้างประมาณ 0.767 เมตร |
| ช่วงท้ายช่องบันไดด้านตะวันออกและขอบชานพัก | เตรียมผนังปิด/ราวตามแนวโครงสร้างเดิม รอตรวจจริงใน Editor |
| รอยต่อผนังโถงด้านใต้กับประตูด้านตะวันออกของห้องเล็กที่ล็อก | โครงสร้างกำกวม ให้ตรวจตำแหน่งภายหลัง ไม่อุดทับช่องประตูโดยเดา |

## Geometry Problems Fixed

**แก้ใน source แล้ว:** ตัวสร้างขั้นบันไดและตัวสร้างพื้น/เพดานโถง ไม่กลับไปสร้าง slab ซ้อนกันในการสร้างครั้งต่อไป

**เตรียมซ่อมในฉากเดิมแล้ว แต่ยังไม่ได้รัน:** เปลี่ยนขนาดขั้นโดยคงด้านบน, ปิด seam โครงสร้าง, ราวป้องกันช่องเปิด, แบ่ง slab เดิมและเพิ่มชิ้นส่วนที่เหลือโดยคง object อ้างอิงเดิม, เพิ่ม Collider เฉพาะกล่องโครงสร้างที่ขาด, ลบแผงกล่องซ้ำแบบตรงกันทั้งหมดและวัสดุ/Layer/Collider ตรงกันเท่านั้น

ส่วน custom mesh ที่ไม่สามารถตัดสินได้จะรายงานให้ตรวจ ไม่มีการแทนทั้งอาคารหรือรื้อห้อง/ประตู/ทางเดิน

Validator ตรวจพื้นที่พื้น/เพดาน ทางเดินหลัก ทางแยก โถง ห้องที่เข้าถึงได้ ห้องภาคไฟฟ้า ห้องคอมพิวเตอร์ Server และพื้นที่ Ending รวมถึงแนวผนังที่ไม่ใช่ช่องประตู ตรวจ MeshCollider, missing scripts, Collider ปิดทับช่องประตู และ capsule เหนือขั้นจริง

## Lighting Changes

ฉากที่บันทึกอยู่ยังเปิดไฟเพดาน **53/53 ดวง** เครื่องมือพร้อมใช้โปรไฟล์ดังนี้:

- เลือกประมาณ 30% ต่อกลุ่มชั้น; รักษาไฟที่ Story Event อ้างอิง จุดใน Office/Server และไฟชานพักสลับชั้น จำนวนจริงจะเขียนใน `LevelRepairResults.json` หลัง Apply
- ปิด Directional Light, เอา skybox ออก, ลด ambient/reflection และใช้พื้นหลังกล้องสีมืดเพื่อไม่ให้เห็นฉากหลังสว่างเหมือนกลางวัน
- ไฟทั่วไป intensity 0.62/range 7; Office 0.65/range 8; Server 0.85/range 7.5 เป็นค่าตั้งต้นที่ต้องดูภาพจริง
- ไฟฉายโทรศัพท์เดิมคงอยู่ จำกัดไฟเพดานที่ใช้เงาไม่เกิน 4 ดวงทั้งฉากเพิ่มเติมจากไฟฉาย ไม่เพิ่ม Light หรือ Props ตกแต่ง
- NightLighting เลือกหลอดทางเดินแต่ละชั้น ทำ single dim/blackout/recovery เฉพาะดวง มีเสียง hum แบบ spatial และช่วงพัก 28–52 วินาที มีได้ครั้งละหนึ่งดวง
- Reduced Flashing ใช้การหรี่ต่อเนื่องที่เหลือแสงอย่างน้อย 65%; ไม่สร้าง strobe ต่อเนื่อง
- คืน intensity ก่อน Story Event, หยุดระหว่าง Ghost Encounter/Ending และไม่เขียนทับ `Light.enabled` ที่ระบบชั้นและ H01 เป็นเจ้าของ

ระบบไฟ H01 ถูกแก้ไม่ให้กลับมาติดจากการคืนค่า FloorVisibility เมื่อเปลี่ยนชั้นหรือโหลด checkpoint

## Tests Passed

| การตรวจ | ผลจริง |
|---|---|
| คอมไพล์ด้วย compiler/assembly ของ Unity ที่ติดตั้ง | Runtime 24 และ Editor 5 ไฟล์ผ่าน, Warning เป็น Error |
| กติกา/Checkpoint บน .NET | 457 assertions ผ่าน รวม floor gates ทุก Stage, puzzle dependencies, note/key gate และ Inventory/discovery round trips |
| อ่านไฟล์ฉากจริงแบบไม่แก้ไข | อ่านได้ 443 axis-aligned BoxCollider; hash ฉากเดิมไม่เปลี่ยน |
| ตรวจประตูใน snapshot | F3 ใช้ floor3_key, F4 permanentlyLocked; F5 ยังต้องมี phone |
| Backup | ตรวจพบฉาก โน้ต และ source เดิมใน ZIP |

คำสั่งทดสอบ:

```powershell
& ./Tools/CompileGame.ps1
dotnet build Tools/Tests/CampaignRules.Tests.csproj --no-restore -p:UseAppHost=false -o Temp/LevelRepairRules --verbosity quiet
dotnet Temp/LevelRepairRules/CampaignRules.Tests.dll
& ./Tools/InspectLevelSnapshot.ps1
```

การรัน DLL ใช้ผล build ในโฟลเดอร์แยก เพื่อหลีกเลี่ยง apphost เดิมที่ถูก process อื่นล็อกอยู่ ไม่ได้แก้ไขหรือลบ process ของ Unity

## Tests Not Executed

- ยังไม่ได้รันเครื่องมือซ่อมและ Physics Validator ใน Editor
- ยังไม่ได้อบ NavMesh ใหม่หรือทดสอบ path query หลังซ่อมจริง
- ยังไม่ได้เดิน/วิ่งขึ้นลง 2↔5, ตรวจการติดหัว การทะลุพื้น และการกระตุกของกล้องใน Play Mode
- ยังไม่ได้เปิดประตู F3 ก่อน/หลังได้กุญแจใน runtime หรือทดสอบ Ghost เดินผ่านบันไดจริง
- ยังไม่ได้ทดสอบการเล็งกุญแจใต้ชั้นกับเมาส์/ปุ่ม E, Prompt, note panel และ checkpoint บนเครื่องเล่นจริง
- ยังไม่ได้ตรวจภาพ Lighting, Flashlight, Reduced Flashing, H01–H10, Hiding, Microphone, Office Encounter, Server Puzzle หรือ False Escape หลัง Apply
- ยังไม่ได้วัด Frame Time, GPU cost หรือใช้ Profiler
- Snapshot ไม่ประเมิน Collider ที่หมุน/stripped prefab อีก 222 ชิ้น และไม่ได้ยืนยันทุก MeshCollider หรือทุกช่องแคบด้วย PhysX

## Remaining Issues / ขั้นตอนรันใน Unity

เปิด `AfterHours_FullGame.unity` และหยุด Play Mode จากนั้นใช้เมนู **AFTER HOURS → Level Repair** ตามลำดับ:

1. **1 Repair Open Campaign (no rebuild)** — backup, ซ่อมฉากเดิม, ปรับกุญแจ/โน้ต/แสง และบันทึก
2. **2 Rebuild Continuous Navigation** — อบจาก PhysicsColliders, เก็บ asset ใหม่, ตรวจทางขึ้น/ลงระหว่างชั้นก่อนบันทึก หาก bake ไม่สำเร็จหรือทางบันไดไม่ครบจะคืน NavMesh เดิมใน Editor
3. **3 Validate Geometry And Gates** — อ่าน `Assets/_Game/Documentation/LevelRepairResults.json` ดู `errors`, `review`, `phase`, `sceneSaved`, `navMeshRebuilt`
4. เข้า Play Mode ทดสอบ Checklist ด้านล่าง ค่า `playModeTested` ในรายงานเครื่องมือจะยังเป็น false เพราะ validator ไม่ได้ทดสอบการเล่นจริง

เมนูทั้งสามไม่มี modal dialog; หาก IPC timeout ระหว่าง bake ให้ตรวจ `LevelRepairResults.json` ก่อนสั่งซ้ำ

เรียกจาก Unity C# eval ได้ด้วย:

```csharp
AfterHours.Editor.CampaignLevelRepair.RepairOpenCampaign();
AfterHours.Editor.CampaignLevelRepair.RebuildNavigation();
AfterHours.Editor.CampaignLevelRepair.ValidateOpenCampaign();
```

ให้เรียกแยกทีละคำสั่งและอ่านผลระหว่างขั้น

### Play Mode checklist

- [ ] เดินและวิ่ง 2→3→4→5 และ 5→4→3→2 ได้ ไม่ติดหัว ไม่ทะลุพื้น/เพดาน ไม่ตกนอกอาคาร กล้องไม่กระตุกผิดปกติ
- [ ] F3 ล็อกก่อน key/office encounter, เปิดหลังผ่านตามเรื่อง; F4 ล็อกตลอด
- [ ] Ghost เดินผ่านทุก flight และประตูที่ปลดล็อก ไม่มีการใช้ Teleport เพื่อแก้บันได
- [ ] ไปหน้าภาคไฟฟ้าก่อนอ่านโน้ต ไม่มี Key Prompt และเก็บไม่ได้
- [ ] อ่านโน้ตแล้วก้มเล็งใต้ขอบ Key shelf เก็บได้ สถานะค้นพบ/เก็บและ Inventory อยู่หลัง Continue
- [ ] พื้น/เพดานโถงและห้องเล็กไม่มี z-fighting; ประตูจริงไม่ถูก Collider ปิด
- [ ] ทางเดินมีช่วงมืด ไฟฉายช่วยได้ Office มีมุมมืดแต่เห็นจุดซ่อน Server อ่าน Puzzle ได้ ขั้นบันไดอ่านรูปทรงได้
- [ ] มีไฟผิดปกติเฉพาะจุด เว้นช่วง และ Reduced Flashing ทำงาน
- [ ] H01 ไม่ติดคืนเมื่อเปลี่ยนชั้น/โหลด; H02–H10 และ Office Event ยังทำงาน
- [ ] ตรวจ Microphone, Hiding, Server Puzzle, Checkpoint, Inventory และ False Escape ครบ
- [ ] ตรวจ Frame Time/Profiler เทียบก่อน Apply

จุดที่ยังต้องผู้พัฒนาตรวจโครงสร้าง: รอยต่อใกล้ประตูด้านตะวันออกของห้องพักอาจารย์เล็กกับผนังโถงด้านใต้บนชั้น 2/3/5 ไม่ได้สร้างห้องใหม่หรือปิดประตูนั้นเพื่ออุดช่องโดยเดา

## เอกสารอ้างอิง API

อ่าน `Character Controller component reference` และ `Physics.OverlapCapsule` ของ Unity 6000.6 และ source `NavMeshSurface.BuildNavMesh` ใน package ที่ติดตั้ง เพื่อเลือกการตรวจ capsule และการคืนข้อมูล bake เดิม

- https://docs.unity3d.com/6000.6/Documentation/Manual/class-CharacterController.html
- https://docs.unity3d.com/6000.6/Documentation/ScriptReference/Physics.OverlapCapsule.html
- `Library/PackageCache/com.unity.ai.navigation@134dd6a3b97b/Runtime/NavMeshSurface.cs`
