using System.Collections.Generic;

namespace AfterHours.Editor
{
    // What the player reads when a paper's description is opened: Thai, told as plain prose over the whole screen (CampaignHUD.InspectView).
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
            // ---------------------------------------------------------------- the few wall sheets that matter (by print name)
            {"Taped_Night", ("กระดาษเขียนด้วยลายมือ", "อย่าอยู่เกินสองทุ่ม\n\nเขายังสอนอยู่\n\nอย่าตอบถ้าเขาเรียกชื่อ")},
            {"Poster_Missing", ("ประกาศตามหา", "นายภูริ อายุ 21 ปี นักศึกษาชั้นปีที่ 3 สาขาวิศวกรรมไฟฟ้า สูงประมาณ 172 ซม. สวมชุดนักศึกษา\n\nพบเห็นครั้งสุดท้าย ชั้น 5 วันที่ 12 พฤศจิกายน 2569\n\nหากพบเห็น โปรดแจ้ง รปภ. 2222")},
            {"ResistorChart", ("รหัสสีตัวต้านทาน", "แผ่นเทียบสีกับตัวเลข สำหรับอ่านค่าตัวต้านทานแบบ 5 แถบ ของห้องปฏิบัติการวงจรไฟฟ้า")},
            {"MorseChart", ("รหัสมอร์ส ตัวเลข 0 - 9", "แผ่นประกอบวิชาระบบสื่อสารเบื้องต้น จุดคือสัญญาณสั้น ขีดคือสัญญาณยาว")},
            {"PatchChart", ("วงจรไฟสำรอง ห้องเครือข่าย ชั้น 3", "กระแสไฟที่วงจรทั้งแปดใช้ แถบสีเขียวคือระบบเน็ต\n\nเครื่องสำรองไฟจ่ายรวมกันได้ไม่เกิน 10 แอมป์")},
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
                    left.Remove(text.Key); if (doc.title == text.Value.title && doc.body == text.Value.body) continue;
                    doc.title = text.Value.title; doc.body = text.Value.body; UnityEditor.EditorUtility.SetDirty(doc); changed++;
                }
            }
            UnityEditor.AssetDatabase.SaveAssets(); UnityEngine.Debug.Log("STORY TEXTS changed " + changed + ", without a document: " + string.Join(", ", left));
            if (left.Count > 0) throw new System.InvalidOperationException("Texts without a document: " + string.Join(", ", left));
        }
        public static string Title(string id) => All[id].title;
        public static string Body(string id) => All[id].body;
    }
}
