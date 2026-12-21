using System.Collections.Generic;

namespace AfterHours.Editor
{
    // What the player reads when a paper's description is opened, in Thai (All) and in English (English; the papers themselves stay Thai): told as plain prose over the whole screen (CampaignHUD.InspectView).
    // Lines break by themselves at spaces and at "|", which marks a place between two words and is never shown. "\n\n" starts a paragraph.
    // No rich text. DocumentInspectCheck fails if a text runs off the screen.
    // Only what is written on the thing or can be seen on it, in a neutral voice: no added hints, no advice for the player, no remarks
    // about how strange it is (the owner's wish). StoryTexts.Apply (-quit) brings the document assets up to date without a map rebuild.
    public static class StoryTexts
    {
        public static readonly Dictionary<string, (string title, string body)> All = new Dictionary<string, (string, string)> {
            // ---------------------------------------------------------------- the story
            {"research_notice", ("ประกาศภาควิชาวิศวกรรมไฟฟ้า",
                "ห้องเครือข่ายชั้น 3 ปิดปรับปรุงหลังเหตุเพลิงไหม้ห้อง EE-417 ห้ามบุคคลที่ไม่เกี่ยวข้องเข้า\n\n" +
                "กุญแจห้องเครือข่ายเก็บรวมไว้กับแฟ้มรายงานเหตุการณ์ บนโต๊ะมุมในสุดของห้องภาควิชาฯ ชั้น 5\n\n" + CampaignLevelRepair.KeyClue +
                "\n\nประกาศ ณ วันที่ 14 ธันวาคม 2569\nผศ.ดร.ธนา วงศ์ประเสริฐ หัวหน้าภาควิชา")},
            {"keybox_log", ("ทะเบียนยืม-คืนกุญแจ",
                "ตู้กุญแจหน้าห้องภาควิชา ชั้น 5 รายการวันที่ 8 ถึง 15 ธันวาคม\n\n" +
                "รายการสุดท้าย วันที่ 15 ธันวาคม เวลา 00.05 น. กุญแจห้องภาควิชา ผู้ยืม อ.ประเสริฐ ช่องเวลาคืนว่างอยู่\n\n" +
                "หมายเหตุจากงานอาคารสถานที่: เปลี่ยนรหัสตู้แล้ว ใช้ตัวต้านทานสาธิตของ อ.ประเสริฐ สามตัว ตัวละหลัก ตามตำแหน่งแถบสี")},
            {"resistor_1", ("ตัวต้านทานสาธิต", "แบบจำลองตัวต้านทานขนาดใหญ่ ใช้ประกอบการสอน ถูกไฟไหม้จนดำ เหลือแถบสีทองที่ปลาย กับแถบสี{สี}อีกแถบเดียว")},
            {"resistor_2", ("ตัวต้านทานสาธิต", "แบบจำลองตัวต้านทานขนาดใหญ่ ใช้ประกอบการสอน ผิวไหม้เกรียม เห็นแถบสี{สี}แถบเดียว กับแถบสีทองที่ปลาย")},
            {"resistor_3", ("ตัวต้านทานสาธิต", "แบบจำลองตัวต้านทานขนาดใหญ่ ใช้ประกอบการสอน มีเขม่าจับทั้งตัว แถบสีที่ยังเหลือคือสี{สี} กับสีทองที่ปลาย")},
            {"office_key", ("กุญแจห้องภาควิชาฯ", "กุญแจสำรอง ห้อยป้ายสีแดง")},
            {"merit_flyer", ("ใบบอกบุญครบรอบ 2 ปี",
                "ขอเชิญร่วมทำบุญอุทิศส่วนกุศลให้ ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย\n11 ธันวาคม 2510 - 11 ธันวาคม 2567\n\n" +
                "วันศุกร์ที่ 11 ธันวาคม 2569 เวลา 07.00 น. ตักบาตรพระสงฆ์ 9 รูป ณ ลานหน้าอาคารวิศวกรรมไฟฟ้า\n\nงดใช้ห้อง EE-417 ชั้น 4 (ปิดปรับปรุง)")},
            {"night_memo", ("บันทึกข้อความ งานอาคารสถานที่",
                "เรื่อง การปฏิบัติงานของแม่บ้านกะกลางคืน ลงวันที่ 1 ธันวาคม 2569\n\n" +
                "งดทำความสะอาดชั้น 4 ทุกห้อง เลิกงานและออกจากอาคารก่อนเวลา 20.00 น. หากได้ยินเสียงเรียกชื่อ ห้ามขานรับ และห้ามเปิดตู้กุญแจหน้าห้องภาควิชาฯ ชั้น 5\n\n" +
                "ช่องลงชื่อหัวหน้างานว่างอยู่")},
            {"newspaper_fire", ("หนังสือพิมพ์ 12 ธันวาคม 2567",
                "ไฟไหม้ห้องปฏิบัติการไฟฟ้ากำลัง EE-417 ชั้น 4 อาคารวิศวกรรมไฟฟ้า เมื่อคืนวันที่ 11 ธันวาคม ตำรวจสันนิษฐานว่าไฟฟ้าลัดวงจร\n\n" +
                "ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย เสียชีวิตในที่เกิดเหตุ นักศึกษาชั้นปีที่ 3 สี่คน|หนีออกมาทางหน้าต่างได้\n\n" +
                "มีลายมือปากกาสีน้ำเงินเขียนไว้ว่า 417 และ “เราปิดประตูตามหลัง”")},
            {"student_note", ("สมุดแล็บของต้น",
                "คืนนั้นเราสี่คนอยู่ในแล็บ 417 อาจารย์ไม่ให้ใครกลับจนกว่าจะเสร็จ เบรกเกอร์ระเบิด ไฟลามเร็วมาก เราพังหน้าต่างออกมาได้ อาจารย์ยังอยู่ข้างใน แล้วเราก็ปิดประตูตามหลัง\n\n" +
                "ภูริหายไปแล้ว คนต่อไปคือใคร\n\nต้น")},
            {"records", ("รายงานการสอบสวนข้อเท็จจริง",
                "กรณีเพลิงไหม้ห้อง EE-417 ชั้น 4 วันที่ 11 ธันวาคม 2567\n\n" +
                "พยานเป็นนักศึกษาสี่คน ภูริ ขาดเรียนตั้งแต่ 12 พฤศจิกายน 2569 ต้น ขาดเรียนตั้งแต่ 3 ธันวาคม 2569 มินท์ ขาดเรียน แก้ว ขาดเรียน\n\n" +
                "พยานทั้งสี่ออกจากห้องทางหน้าต่าง และไม่มีผู้ใดแจ้งว่ายังมีผู้ติดอยู่ภายใน ประตูห้องอยู่ในสภาพปิดเมื่อเจ้าหน้าที่ไปถึง พยานทุกรายขอไม่ให้การเพิ่มเติม\n\nสรุป ไม่พบผู้กระทำผิด ให้ยุติเรื่อง")},
            {"computer_log", ("บันทึกการบำรุงรักษาระบบเครือข่าย",
                "ห้อง Server ชั้น 3\n\n" +
                "2 ธ.ค.  UPS สำรองไฟ จ่ายได้ไม่เกิน 10 แอมป์\n4 ธ.ค.  เปิดเกินกำลัง เบรกเกอร์จะเด้งกลับเอง\n5 ธ.ค.  ไฟดับ ให้ปิดแอร์กับไฟห้องก่อน เน็ตจึงจะขึ้น\n8 ธ.ค.  รหัสตู้ ดูไฟกะพริบสุดทางเดิน ชั้น 2 3 5\n9 ธ.ค.  จอห้องแล็บเปิดเองตอนตี 2 อีกแล้ว\n\nผู้บันทึก วิทย์ และ ต่อ")},
            // ---------------------------------------------------------------- old leaflets about beliefs, as printed
            {"belief_substitute", ("ใบปลิวเก่า เรื่องตัวตายตัวแทน",
                "ผู้ที่ตายโหง คือตายก่อนถึงเวลาอันควร เชื่อกันว่าวิญญาณจะวนเวียนอยู่ตรงที่ตาย ไปผุดไปเกิดไม่ได้ จนกว่าจะมีคนมาตายแทน|ในที่เดียวกัน\n\n" +
                "ที่ใดมีคนตายซ้ำ เช่น ทางโค้ง ท่าน้ำ หรือลำคลอง ชาวบ้านจึงมักพูดกันว่า ที่นั่นมีตัวตายตัวแทน\n\n" +
                "ญาติของผู้ตายจะนิมนต์พระไปสวดตรงจุดเกิดเหตุ เชิญวิญญาณกลับบ้าน แล้วทำบุญอุทิศส่วนกุศลให้\n\nพิมพ์ พ.ศ. 2525")},
            {"belief_dusk", ("ใบปลิวเก่า ห้ามนอนช่วงโพล้เพล้",
                "นอนตอนตะวันตกดิน คนโบราณเรียกว่า นอนทับตะวัน\n\nเชื่อกันว่าขวัญจะหลุดออกจากร่าง และถูกผีอำได้ง่าย ตื่นมาแล้วจะมึนหัว ไม่มีแรง\n\n" +
                "ผู้ใหญ่จึงมักปลุกลูกหลานให้ตื่นก่อนฟ้ามืด\n\nพิมพ์ พ.ศ. 2525")},
            {"belief_rollcall", ("ใบปลิวเก่า ห้ามขานรับเสียงเรียกตอนกลางคืน",
                "คนโบราณสอนลูกหลานว่า ถ้าได้ยินเสียงเรียกชื่อตอนกลางคืน อย่าขานรับ เพราะเสียงนั้นอาจไม่ใช่คนเรียก ถ้าขานรับ ผีจะตามเข้าบ้าน ให้นิ่งไว้ก่อน จนแน่ใจว่าเป็นเสียงของคนรู้จัก\n\n" +
                "ผู้ใหญ่ใช้คำสอนนี้เตือนเด็ก ไม่ให้เปิดประตู|หรือออกจากบ้านยามวิกาล\n\nพิมพ์ พ.ศ. 2525")},
            // ---------------------------------------------------------------- the few wall sheets that matter (by print name)
            {"Taped_Night", ("กระดาษเขียนด้วยลายมือ", "อย่าอยู่เกินสองทุ่ม\n\nเขายังสอนอยู่\n\nอย่าตอบถ้าเขาเรียกชื่อ")},
            {"Poster_Missing", ("ประกาศตามหา", "นายภูริ อายุ 21 ปี นักศึกษาชั้นปีที่ 3 สาขาวิศวกรรมไฟฟ้า สูงประมาณ 172 ซม. สวมชุดนักศึกษา\n\nพบเห็นครั้งสุดท้าย ชั้น 5 วันที่ 12 พฤศจิกายน 2569\n\nหากพบเห็น โปรดแจ้ง รปภ. 2222")},
            {"ResistorChart", ("รหัสสีตัวต้านทาน", "แผ่นเทียบสีกับตัวเลข สำหรับอ่านค่าตัวต้านทานแบบ 5 แถบ ของห้องปฏิบัติการวงจรไฟฟ้า")},
            {"MorseChart", ("รหัสมอร์ส ตัวเลข 0 - 9", "แผ่นประกอบวิชาระบบสื่อสารเบื้องต้น จุดคือสัญญาณสั้น ขีดคือสัญญาณยาว")},
            {"PatchChart", ("วงจรไฟสำรอง ห้องเครือข่าย ชั้น 3", "กระแสไฟที่วงจรทั้งแปดใช้ แถบสีเขียวคือระบบเน็ต\n\nเครื่องสำรองไฟจ่ายรวมกันได้ไม่เกิน 10 แอมป์")},
        };
        public static readonly Dictionary<string, (string title, string body)> English = new Dictionary<string, (string, string)> {
            {"research_notice", ("Notice from the Department of Electrical Engineering",
                "The network room on floor 3 is closed for repairs after the fire in room EE-417. No unauthorised persons.\n\n" +
                "The key to the network room is kept with the incident file, on the desk in the farthest corner of the department office, floor 5.\n\n" +
                "The spare key to the department office is in the grey key cabinet beside its door. Building Services has changed the cabinet's code. For details see the key register.\n\n" +
                "Announced on 14 December 2026\nAsst. Prof. Dr. Thana Wongprasert, Head of Department")},
            {"keybox_log", ("Key register",
                "The key cabinet outside the department office, floor 5. Entries from 8 to 15 December.\n\n" +
                "Last entry: 15 December, 00.05. Key to the department office. Taken by Prof. Prasert. The time of return is blank.\n\n" +
                "Note from Building Services: the cabinet's code has been changed. It uses Prof. Prasert's three demonstration resistors, one digit each, by the position of the colour band.")},
            {"resistor_1", ("Demonstration resistor", "A large model of a resistor, used for teaching. Burnt black. A gold band is left at one end, and a single {สี} one.")},
            {"resistor_2", ("Demonstration resistor", "A large model of a resistor, used for teaching. Its surface is charred. One {สี} band can be seen, and a gold one at the end.")},
            {"resistor_3", ("Demonstration resistor", "A large model of a resistor, used for teaching. Covered in soot. The bands that are left are {สี}, and gold at the end.")},
            {"office_key", ("Key to the department office", "A spare key with a red tag.")},
            {"merit_flyer", ("Invitation to a merit-making, second anniversary",
                "You are invited to make merit in memory of Asst. Prof. Dr. Prasert Sriwongchai\n11 December 1967 - 11 December 2024\n\n" +
                "Friday 11 December 2026, 7.00. Alms for nine monks in front of the Electrical Engineering Building.\n\nRoom EE-417 on floor 4 is not in use (closed for repairs).")},
            {"night_memo", ("Memorandum, Building Services",
                "Subject: night cleaning staff. Dated 1 December 2026.\n\n" +
                "Do not clean any room on floor 4. Finish work and leave the building before 20.00. If you hear your name called, do not answer. Do not open the key cabinet outside the department office on floor 5.\n\n" +
                "The supervisor's signature is blank.")},
            {"newspaper_fire", ("Newspaper, 12 December 2024",
                "Fire in the power laboratory EE-417, floor 4 of the Electrical Engineering Building, on the night of 11 December. Police suspect a short circuit.\n\n" +
                "Asst. Prof. Dr. Prasert Sriwongchai died at the scene. Four third-year students escaped through a window.\n\n" +
                "Written on it in blue pen: 417, and \u201cWe shut the door behind us.\u201d")},
            {"student_note", ("Ton's lab book",
                "The four of us were in lab 417 that night. He would not let anyone go home until we had finished. The breaker blew. The fire spread so fast. We broke a window and got out. He was still inside, and we shut the door behind us.\n\n" +
                "Phuri is gone. Who is next?\n\nTon")},
            {"records", ("Report of the inquiry",
                "The fire in room EE-417, floor 4, on 11 December 2024.\n\n" +
                "The witnesses are four students. Phuri, absent since 12 November 2026. Ton, absent since 3 December 2026. Mint, absent. Kaew, absent.\n\n" +
                "All four left the room through the window, and none of them reported that anyone was still inside. The door was shut when the firefighters arrived. All the witnesses declined to say more.\n\nConclusion: no one at fault. The case is closed.")},
            {"computer_log", ("Network maintenance log",
                "Server room, floor 3\n\n" +
                "2 Dec   The UPS gives 10 amps at most.\n4 Dec   Switch on too much and the breaker throws itself back.\n5 Dec   Power cut. Turn off the air conditioning and the room lights first, or the network will not start.\n8 Dec   Cabinet code: see the blinking lights at the end of the corridor, floors 2, 3 and 5.\n9 Dec   The lab screen came on by itself at 2 a.m. again.\n\nWritten by Wit and Tor")},
            {"belief_substitute", ("Old leaflet: the one who takes your place",
                "It is believed that the spirit of someone who dies violently, before their time, stays where they died. It cannot be reborn until somebody else dies in the same place.\n\n" +
                "Where people die again and again, on a bend in the road, at a landing or in a canal, villagers say the dead are looking for someone to take their place.\n\n" +
                "The family invites monks to chant at the spot, calls the spirit home and makes merit for it.\n\nPrinted in 1982")},
            {"belief_dusk", ("Old leaflet: do not sleep at dusk",
                "Sleeping while the sun goes down is called \u201clying on the sun\u201d.\n\nIt is believed that the soul slips out of the body then, and that ghosts can easily sit on the sleeper. They wake dizzy and without strength.\n\n" +
                "So the old people wake the children before dark.\n\nPrinted in 1982")},
            {"belief_rollcall", ("Old leaflet: do not answer a voice at night",
                "The old people teach that if you hear your name called at night you must not answer, for it may not be a person calling. If you do, the ghost follows you into the house. Keep still until you are sure that it is someone you know.\n\n" +
                "They use this to keep children from opening the door or going out late at night.\n\nPrinted in 1982")},
            {"Taped_Night", ("Handwritten sheet", "Do not stay after eight\n\nHe is still teaching\n\nDo not answer if he calls your name")},
            {"Poster_Missing", ("Missing person", "Mr Phuri, aged 21, third-year student of electrical engineering. About 172 cm tall, wearing a student uniform.\n\nLast seen on floor 5, 12 November 2026.\n\nIf you see him, please call security: 2222")},
            {"ResistorChart", ("Resistor colour code", "A chart of colours and digits for reading resistors with five bands, from the circuits laboratory.\n\nBlack 0   Brown 1   Red 2   Orange 3   Yellow 4\nGreen 5   Blue 6   Violet 7   Grey 8   White 9")},
            {"MorseChart", ("Morse code, digits 0 - 9", "A sheet for the introductory course in communication systems. A dot is a short signal, a dash is a long one.")},
            {"PatchChart", ("Backup power, network room, floor 3", "The current each of the eight circuits draws. The green rows are the network.\n\nThe UPS gives 10 amps in all.\n\nRoom lights 3   Fibre line 2   Air conditioning 5   Router 3\nCameras 2   Rack fan 2   Student files 4   Main switch 3")},
        };
        public static void Apply()
        {
            int changed = 0; var left = new HashSet<string>(All.Keys);
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:CampaignDocument", new[] { "Assets/_Game/ScriptableObjects" }))
            {
                var doc = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignDocument>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                foreach (var text in All)
                {
                    if (!string.Equals(text.Key, doc.id, System.StringComparison.OrdinalIgnoreCase)) continue;
                    left.Remove(text.Key); var en = English[text.Key]; if (doc.title == text.Value.title && doc.body == text.Value.body && doc.titleEnglish == en.title && doc.bodyEnglish == en.body) continue;
                    doc.title = text.Value.title; doc.body = text.Value.body; doc.titleEnglish = en.title; doc.bodyEnglish = en.body; UnityEditor.EditorUtility.SetDirty(doc); changed++;
                }
            }
            UnityEditor.AssetDatabase.SaveAssets(); UnityEngine.Debug.Log("STORY TEXTS changed " + changed + ", without a document: " + string.Join(", ", left));
            if (left.Count > 0) throw new System.InvalidOperationException("Texts without a document: " + string.Join(", ", left));
        }
        public static string Title(string id) => All[id].title;
        public static string Body(string id) => All[id].body;
    }
}
