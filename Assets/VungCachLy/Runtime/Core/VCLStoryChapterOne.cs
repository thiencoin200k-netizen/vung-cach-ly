using System;
using System.Collections.Generic;

namespace VungCachLy.Core
{
    public enum VCLChapter1Beat
    {
        C1_A01_Home0603Day1 = 0,
        C1_A02_BaSauNight2 = 1,
        C1_A03_ReadyToLeave = 2,
        C1_B01_Floor6Hallway = 3,
        C1_C03_StairwellBlackout = 4,
        C1_C04B_Room0405Tragedy = 5,
        C1_D01_BasementH08 = 6,
        C1_D03_GasStation304 = 7,
        C1_D08_CaiRangBridge = 8,
        Completed = 9
    }

    public sealed class VCLDialogueLine
    {
        public string Speaker { get; }
        public string Text { get; }
        public float DurationSeconds { get; }

        public VCLDialogueLine(string speaker, string text, float durationSeconds = 4.0f)
        {
            Speaker = speaker;
            Text = text;
            DurationSeconds = durationSeconds;
        }
    }

    public sealed class VCLChoicePrompt
    {
        public string Id { get; }
        public string Title { get; }
        public string[] Options { get; }

        public VCLChoicePrompt(string id, string title, params string[] options)
        {
            Id = id;
            Title = title;
            Options = options;
        }
    }

    [Serializable]
    public sealed class VCLCheckpointData
    {
        public int beat;
        public bool watchedNews;
        public bool storedWater;
        public bool checkedFridge;
        public bool checkedPeephole;
        public bool pickedKey;
        public bool pickedPrimaryWeapon;
        public bool gaveFlashlightToBaSau;
        public bool hasB1Key;
        public float startingBatteryPercent = 100f;
        public bool baSauResolved;
        public bool choseNoisyIronDoor;
        public bool room0405ZombieDown;
        public bool metVictim0405;
        public bool skippedRoom0405Warning;
        public bool floor3StairABlocked;
        public bool floor3StairBUnlocked;
        public bool floor1LobbyChecked;
        public bool checkedHeroBikeH08;
        public bool openedGeneratorRoom;
        public bool hasSiphonKit;
        public bool siphonedBike1;
        public bool siphonedBike2;
        public int siphonedCount;
        public bool refueledHeroBike;
        public bool escapedBasement;
        public bool hornTriggered;
        public bool gasFilled;
        public bool bridgeCleared;
        public bool hasFloor5Fuse;
        public bool floor5PowerRestored;
        public List<string> collectedLore = new List<string>();
        public List<string> journalNotes = new List<string>();
    }

    /// <summary>
    /// Chapter 1 story progression state machine unifying VungCachLy-Master-Plan.md,
    /// full apartment-building descent obstacles (including Floor 3 zombie-flooded Stair A -> Stair B detour),
    /// and logical blackout fuel-gathering (B1 generator room siphon -> 2 bikes -> H08 -> exit ramp).
    /// </summary>
    public sealed class VCLChapterOneStateMachine
    {
        public VCLChapter1Beat CurrentBeat { get; private set; } = VCLChapter1Beat.C1_A01_Home0603Day1;

        // Beat 1: Day 1 shelter prep in 0603
        public bool WatchedNews { get; private set; }
        public bool StoredWater { get; private set; }
        public bool CheckedFridge { get; private set; }

        // Beat 2: Night 2 blackout + peephole + Bà Sáu consequence
        public bool CheckedPeephole { get; private set; }
        public bool GaveFlashlightToBaSau { get; private set; }
        public bool HasB1Key { get; private set; }
        public float StartingBatteryPercent { get; private set; } = 100f;
        public bool BaSauResolved { get; private set; }

        // Beat 3: Tactical loadout before leaving 0603
        public bool PickedKey { get; private set; }
        public bool PickedPrimaryWeapon { get; private set; }

        // Stairwell + Room 0405 + Floor 3 Zombie-Flooded Detour + Floor 1 Lobby
        public bool ChoseNoisyIronDoor { get; private set; }
        public bool Room0405ZombieDown { get; private set; }
        public bool MetVictim0405 { get; private set; }
        public bool SkippedRoom0405Warning { get; private set; }
        public bool Floor3StairABlocked { get; private set; }
        public bool Floor3StairBUnlocked { get; private set; }
        public bool Floor1LobbyChecked { get; private set; }
        public readonly List<string> JournalNotes = new List<string>();
        readonly HashSet<string> journalKeys = new HashSet<string>();

        // Logical Basement B1 fuel sequence
        public bool CheckedHeroBikeH08 { get; private set; }
        public bool OpenedGeneratorRoom { get; private set; }
        public bool HasSiphonKit { get; private set; }
        public bool SiphonedBike1 { get; private set; }
        public bool SiphonedBike2 { get; private set; }
        public int SiphonedCount => (SiphonedBike1 ? 1 : 0) + (SiphonedBike2 ? 1 : 0);
        public bool RefueledHeroBike { get; private set; }
        public bool EscapedBasement { get; private set; }
        public bool HornTriggered { get; private set; }
        public bool GasFilled { get; private set; }
        public bool BridgeCleared { get; private set; }
        public bool HasFloor5Fuse { get; private set; }
        public bool Floor5PowerRestored { get; private set; }
        public const int TotalLoreCount = 6;
        public readonly List<string> CollectedLore = new List<string>();
        readonly HashSet<string> loreKeys = new HashSet<string>();

        public VCLChoicePrompt ActiveChoice { get; private set; }
        public readonly Queue<VCLDialogueLine> PendingLines = new Queue<VCLDialogueLine>();
        readonly HashSet<string> firedDialogue = new HashSet<string>();

        public bool RequiresBlackout => CurrentBeat >= VCLChapter1Beat.C1_A02_BaSauNight2;

        public VCLChapterOneStateMachine()
        {
            EnqueueOnce("a01_intro",
                new VCLDialogueLine("Tuất (điện thoại)", "Mỹ ơi, ở yên trong nhà nha! Dưới đường Nguyễn Việt Hồng kẹt cứng, có người la hét dữ lắm."),
                new VCLDialogueLine("Mỹ", "Hai đứa mới khóa ban công rồi. Để em với anh Thiên kiểm tra tin tức, nước với đồ ăn."),
                new VCLDialogueLine("Thiên", "Mình coi PC/TV hoặc ra ban công trước đi em, rồi hứng nước vòi bếp với kiểm tra tủ lạnh."));
        }

        public string CurrentObjective => CurrentBeat switch
        {
            VCLChapter1Beat.C1_A01_Home0603Day1 => BuildA01Objective(),
            VCLChapter1Beat.C1_A02_BaSauNight2 => BuildA02Objective(),
            VCLChapter1Beat.C1_A03_ReadyToLeave => BuildA03Objective(),
            VCLChapter1Beat.C1_B01_Floor6Hallway => "Hành lang T6: Đi khom (Ctrl/C) tới Thang bộ A · ném lon bia (G) đánh lạc hướng",
            VCLChapter1Beat.C1_C03_StairwellBlackout => "Thang bộ mất điện: Bám biển LỐI THOÁT xanh xuống Tầng 4",
            VCLChapter1Beat.C1_C04B_Room0405Tragedy => BuildMidFloorsObjective(),
            VCLChapter1Beat.C1_D01_BasementH08 => BuildB1Objective(),
            VCLChapter1Beat.C1_D03_GasStation304 => "Trạm xăng 30/4–3/2: Rút xăng xe bồn hoặc giật máy phát diesel dự phòng",
            VCLChapter1Beat.C1_D08_CaiRangBridge => "Lái xe vượt cầu Cái Răng qua chốt hướng QL1A",
            _ => "Hoàn thành Vertical Slice: Thoát Hầm B1 → Cần Thơ!"
        };

        string BuildMidFloorsObjective()
        {
            if (!Room0405ZombieDown) return "Tầng 4 · Căn 0405: Hạ kẻ nhiễm bệnh cạnh điện thoại vỡ";
            if (Floor3StairABlocked && !Floor3StairBUnlocked)
                return "Tầng 3: Thang A ngập tụi nhiễm bệnh & bị chặn! Vòng hành lang Tầng 3 mở cửa Thang B";
            if (Floor3StairBUnlocked)
                return "Xuống Thang bộ B tới Tầng 1 và vào cửa thép Hầm B1";
            return "Xuống cầu thang tới Hầm B1 (sảnh chính đông đặc tụi nhiễm bệnh)";
        }

        string BuildA01Objective()
        {
            var todo = new List<string>();
            if (!WatchedNews) todo.Add("Xem tin PC/TV/Ban công");
            if (!StoredWater) todo.Add("Mở vòi bếp");
            if (!CheckedFridge) todo.Add("Kiểm tra tủ lạnh");
            return "Nhịp 1 · 0603: " + (todo.Count > 0 ? string.Join(" · ", todo) : "Chờ đêm 2");
        }

        string BuildA02Objective()
        {
            if (!CheckedPeephole) return "Nhịp 2 · Mất điện! Soi mắt thần cửa chính (Peephole0603)";
            if (ActiveChoice != null) return "Phản hồi cô Sáu ngoài cửa [1]/[2]";
            return "Tới cửa chính xử lý tiếng gõ cửa";
        }

        string BuildA03Objective()
        {
            var todo = new List<string>();
            if (!PickedKey) todo.Add("Chìa khóa xe");
            if (!PickedPrimaryWeapon) todo.Add("Chọn 1 vũ khí (Dao bếp / Chảo gang)");
            return "Nhịp 3 · Trang bị: " + (todo.Count > 0 ? string.Join(" · ", todo) : "Mở cửa chính 0603 rời đi!");
        }

        string BuildB1Objective()
        {
            if (!CheckedHeroBikeH08) return "Hầm B1: Tới ô H08 kiểm tra xe của Thiên & Mỹ";
            if (!OpenedGeneratorRoom) return HasB1Key
                ? "Mở khóa phòng máy phát B1 (im lặng bằng chìa cô Sáu)"
                : "Cạy cửa phòng máy phát B1 (CẢNH BÁO: 16 m tiếng ồn!)";
            if (!HasSiphonKit) return "Nhặt ống hút xăng & can 5L trên kệ phòng máy phát";
            if (SiphonedCount < 2) return $"Rút xăng từ xe máy bỏ lại ({SiphonedCount}/2) · dùng còi xe H07 dụ tụi nhiễm bệnh";
            if (!RefueledHeroBike) return "Quay về ô H08 đổ xăng cho xe";
            return "Chạy ra dốc LỐI RA XE → (phía Đông)";
        }

        public bool CanLeaveApartment => PickedKey && PickedPrimaryWeapon && CurrentBeat == VCLChapter1Beat.C1_A03_ReadyToLeave;

        public void RecordInteraction(string interactionId)
        {
            if (string.IsNullOrEmpty(interactionId)) return;
            switch (interactionId)
            {
                case "Computer":
                case "Television":
                case "LaptopPower":
                case "BalconyLook":
                    if (!WatchedNews)
                    {
                        WatchedNews = true;
                        EnqueueOnce("a01_news",
                            new VCLDialogueLine("Đài Cần Thơ", "Phong tỏa tạm thời Ninh Kiều do bùng phát sự cố y tế. Cư dân ở trong nhà, tránh tụ tập."),
                            new VCLDialogueLine("Thiên", "Ngoài cầu kẹt xe cứng hết rồi em ơi. Mình tranh thủ trữ nước trước khi cúp điện."));
                        TryAdvanceFromA01();
                    }
                    break;
                case "Tap":
                    if (!StoredWater)
                    {
                        StoredWater = true;
                        EnqueueOnce("a01_water",
                            new VCLDialogueLine("Mỹ", "Bình 20L sắp cạn rồi, hứng đầy nồi với xô đi anh."),
                            new VCLDialogueLine("Thiên", "Xong rồi em, anh khóa vòi lại kẻo ồn."));
                        TryAdvanceFromA01();
                    }
                    break;
                case "Fridge":
                    if (!CheckedFridge)
                    {
                        CheckedFridge = true;
                        EnqueueOnce("a01_fridge",
                            new VCLDialogueLine("Mỹ", "Mì gói còn 3 vắt, nước suối 2 chai với lon bia cũ... trụ tối đa 2 đêm thôi anh ơi."),
                            new VCLDialogueLine("Thiên", "Ừ em, để mai tính tiếp. Anh giữ lon bia lại, biết đâu cần đánh lạc hướng."));
                        TryAdvanceFromA01();
                    }
                    break;
                case "Peephole0603":
                    if (CurrentBeat == VCLChapter1Beat.C1_A02_BaSauNight2 && !CheckedPeephole)
                    {
                        CheckedPeephole = true;
                        EnqueueOnce("a02_peephole",
                            new VCLDialogueLine("Thiên (nhìn mắt thần)", "Cô Sáu đứng run ngay trước cửa... KHOAN em ơi! Cuối hành lang có bóng người đứng giật giật trong bóng tối!"));
                        OpenBaSauChoice();
                    }
                    break;
                case "Keys":
                    if (!PickedKey)
                    {
                        PickedKey = true;
                        EnqueueOnce("a03_keys",
                            new VCLDialogueLine("Mỹ", "Chìa xe máy ở ô H08 hầm B1. Anh cầm kỹ nha."));
                    }
                    break;
                case "Knife":
                case "DaoBep":
                    PickedPrimaryWeapon = true;
                    EnqueueOnce("a03_knife",
                        new VCLDialogueLine("Thiên", "Dao bếp gọn, ít ồn (4 m) nhưng phải lại gần, để anh cầm mở đường cho em."));
                    break;
                case "CastIronPan":
                case "ChaoGang":
                    PickedPrimaryWeapon = true;
                    EnqueueOnce("a03_pan",
                        new VCLDialogueLine("Thiên", "Chảo gang nặng tay — choáng mạnh nhưng gõ hơi vang (9 m), em nhớ đứng sau lưng anh nha!"));
                    break;
                case "ApartmentDoor":
                    if (CurrentBeat == VCLChapter1Beat.C1_A02_BaSauNight2 && !BaSauResolved)
                    {
                        if (!CheckedPeephole)
                            EnqueueOnce("a02_must_peep",
                                new VCLDialogueLine("Mỹ", "Đừng mở cửa vội anh ơi! Soi mắt thần trước coi ngoài hành lang có gì đi anh."));
                        else
                            OpenBaSauChoice();
                    }
                    else if (CurrentBeat == VCLChapter1Beat.C1_A03_ReadyToLeave)
                    {
                        if (!PickedKey || !PickedPrimaryWeapon)
                        {
                            EnqueueOnce("a03_block",
                                new VCLDialogueLine("Mỹ", "Khoan đã anh! Chưa cầm đủ chìa khóa xe với 1 món vũ khí mà ra ngoài là liều lắm đó!"));
                        }
                        else
                        {
                            CurrentBeat = VCLChapter1Beat.C1_B01_Floor6Hallway;
                            EnqueueOnce("a03_depart",
                                new VCLDialogueLine("Mỹ", "Nhớ đi khom lưng nha anh. Hết điện rồi, đèn pin chỉ bật khi thật sự cần thôi."),
                                new VCLDialogueLine("Thiên", "Ừ em, đi sát sau lưng anh men tường về Thang bộ A. Đừng để tụi nó nghe tiếng chân."));
                        }
                    }
                    break;
                case "IronStairDoor":
                    if (CurrentBeat == VCLChapter1Beat.C1_C03_StairwellBlackout)
                    {
                        ChoseNoisyIronDoor = true;
                        EnqueueOnce("c03_iron",
                            new VCLDialogueLine("Mỹ", "Anh ơi cửa sắt kẽo kẹt lớn quá! Có tiếng chân dưới tầng 4 rồi!"));
                    }
                    break;
                case "HeroBikeH08":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08)
                    {
                        if (!CheckedHeroBikeH08)
                        {
                            CheckedHeroBikeH08 = true;
                            EnqueueOnce("d01_empty",
                                new VCLDialogueLine("Thiên", "Chết rồi em ơi! Kim xăng vạch đỏ — không đủ qua cầu Cái Răng đâu."),
                                new VCLDialogueLine("Mỹ", "Cúp điện nên ra cây xăng lúc này vô ích anh à. Vào phòng máy phát B1 tìm ống hút với can nhựa rút đỡ từ xe khác đi anh!"));
                        }
                        else if (SiphonedCount >= 2 && !RefueledHeroBike)
                        {
                            RefueledHeroBike = true;
                            EnqueueOnce("d01_refuel",
                                new VCLDialogueLine("Thiên", "Đủ 4–5 lít rồi em! Máy nổ được!"),
                                new VCLDialogueLine("Mỹ", "Ra dốc thoát phía Đông lẹ anh ơi, tụi nó kéo lại đông lắm!"));
                        }
                    }
                    break;
                case "GeneratorDoorB1":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && CheckedHeroBikeH08 && !OpenedGeneratorRoom)
                    {
                        OpenedGeneratorRoom = true;
                        if (HasB1Key)
                        {
                            AddJournalNote("gen_silent", "Mở phòng máy phát B1 im lặng bằng chìa khóa cô Sáu đưa.");
                            EnqueueOnce("d01_gen_silent",
                                new VCLDialogueLine("Mỹ", "Cũng hên nãy mình đưa đèn pin cho cô Sáu — chìa khóa cô cho mở cửa êm ru anh ơi!"));
                        }
                        else
                        {
                            AddJournalNote("gen_loud", "Đã cạy cửa phòng máy phát B1 (ồn 16 m — đánh động tụi nhiễm bệnh).");
                            EnqueueOnce("d01_gen_loud",
                                new VCLDialogueLine("Thiên", "Anh phải cạy ổ khóa... RẦM! Chết, cả hầm nghe thấy rồi — lấy lẹ ống hút với can đi em!"));
                        }
                    }
                    break;
                case "SiphonKit":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && OpenedGeneratorRoom && !HasSiphonKit)
                    {
                        HasSiphonKit = true;
                        AddJournalNote("siphon_kit", "Đã lấy ống hút xăng & can nhựa 5L trong phòng máy phát B1.");
                        EnqueueOnce("d01_kit",
                            new VCLDialogueLine("Thiên", "Có ống hút xăng với can 5L rồi em. Đi rút xăng 2 chiếc xe máy bỏ lại gần đây."));
                    }
                    break;
                case "SiphonBike1":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && HasSiphonKit && !SiphonedBike1)
                    {
                        SiphonedBike1 = true;
                        EnqueueOnce("d01_siphon1",
                            new VCLDialogueLine("Mỹ", "Xong 1 bình rồi anh! Nghe tiếng hút ọc ọc gần cột kìa, coi chừng sau lưng — thêm 1 chiếc nữa thôi."));
                    }
                    break;
                case "SiphonBike2":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && HasSiphonKit && !SiphonedBike2)
                    {
                        SiphonedBike2 = true;
                        EnqueueOnce("d01_siphon2",
                            new VCLDialogueLine("Thiên", "Đầy can 5L rồi em ơi! Quay về ô H08 đổ xăng cho xe mình lẹ!"));
                    }
                    break;
                case "MotorbikeAlarm":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && !HornTriggered)
                    {
                        HornTriggered = true;
                        EnqueueOnce("d01_horn",
                            new VCLDialogueLine("Thiên", "Còi chống trộm hú vang cả hầm (22 m)! Đám kia dồn về cột H07 rồi — tranh thủ hành động đi em!"));
                    }
                    break;
                case "BasementExitRamp":
                    if (CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && RefueledHeroBike && !EscapedBasement)
                    {
                        EscapedBasement = true;
                        CurrentBeat = VCLChapter1Beat.C1_D03_GasStation304;
                        EnqueueOnce("d01_escape",
                            new VCLDialogueLine("Mỹ", "Thoát khỏi hầm B1 rồi anh ơi! Mưa nặng hạt quá..."),
                            new VCLDialogueLine("Thiên", "Ôm chặt nha em! Tới trạm xăng 30/4 nhớ: mất điện nên trụ bơm chết, phải tìm xe bồn hoặc giật máy phát diesel dự phòng!"));
                    }
                    break;
                case "GasPump":
                case "GasDieselTanker":
                    if (CurrentBeat == VCLChapter1Beat.C1_D03_GasStation304 && !GasFilled)
                    {
                        GasFilled = true;
                        EnqueueOnce("d03_gas",
                            new VCLDialogueLine("Mỹ", "Đầy xăng dự phòng từ bồn rồi anh ơi! Lên xe vượt cầu Cái Răng lẹ!"));
                        CurrentBeat = VCLChapter1Beat.C1_D08_CaiRangBridge;
                    }
                    break;
                case "PhotoFrame":
                    EnqueueOnce("prop_photo",
                        new VCLDialogueLine("Mỹ", "Tấm hình hai đứa mình chụp ở bến Ninh Kiều hồi Tết... mong qua vụ này anh với em còn quay lại."),
                        new VCLDialogueLine("Thiên", "Chắc chắn qua được mà em. Đứng sát sau lưng anh nha."));
                    break;
                case "Parcels":
                case "ParcelBox":
                    EnqueueOnce("prop_parcels",
                        new VCLDialogueLine("Mỹ", "Mấy đơn hàng khách đặt em chưa kịp giao cho shipper... thôi bỏ hết lại đi anh, mạng mình quan trọng hơn."));
                    break;
                case "Door0601Note":
                    AddJournalNote("note_0601", "Căn 0601: Gia đình đã sơ tán sớm bằng Thang B — để lại ghi chú tránh sảnh thang máy.");
                    EnqueueOnce("prop_0601",
                        new VCLDialogueLine("Thiên (đọc giấy dán cửa 0601)", "'Nhà 0601 đã chạy xuống từ chiều. Thang máy kẹt rồi, ai đi sau nhớ bám Thang bộ!'"));
                    break;
                case "Door0602Locked":
                    EnqueueOnce("prop_0602",
                        new VCLDialogueLine("Mỹ", "Cửa 0602 dán giấy 'Nhà có người, đừng phá'. Thôi mình đi khẽ nha anh, đừng làm ồn kéo tụi nhiễm bệnh lại chỗ bác ấy."));
                    break;
                case "HallwaySuitcase":
                    EnqueueOnce("prop_suitcase",
                        new VCLDialogueLine("Thiên", "Vali ai bỏ lại ngay sảnh thang máy, đồ văng tứ tung... họ chạy gấp lắm em ơi."));
                    break;
                case "Floor5SpareFuse":
                    if (!HasFloor5Fuse)
                    {
                        HasFloor5Fuse = true;
                        AddLore("lore_f5_log", "Sổ trực bảo vệ T5: Cúp điện khẩn do quá tải lúc 21:40 — cầu chì 30A dự phòng cất ở hốc bảo trì.");
                        EnqueueOnce("prop_f5_fuse",
                            new VCLDialogueLine("Mỹ", "Anh ơi! Em thấy cầu chì 30A còn nguyên trong hốc bảo trì tầng 5 nè — mình cắm vào tủ điện cho đèn hành lang sáng lại đỡ nguy hiểm!"));
                    }
                    break;
                case "Floor5Breaker":
                    if (HasFloor5Fuse && !Floor5PowerRestored)
                    {
                        Floor5PowerRestored = true;
                        AddJournalNote("note_f5_restored", "Tầng 5: Đã lắp cầu chì 30A — khôi phục đèn khẩn cấp thang bộ & mở ngăn đồ bảo trì.");
                        EnqueueOnce("prop_f5_restored",
                            new VCLDialogueLine("Thiên", "Cắm vào rồi em! Tách... đèn sự cố cầu thang sáng lại rồi, với trong hộc có thêm băng gạc, pin AA và vải sạch!"));
                    }
                    else
                    {
                        AddJournalNote("note_f5", "Tầng 5: Tủ điện cháy khét sau tiếng nổ; nhặt được xà beng & pin AA dự phòng.");
                        EnqueueOnce("prop_f5_breaker",
                            new VCLDialogueLine("Thiên", "Tủ điện tầng 5 cháy cầu chì rồi em ơi! Có cây xà beng thợ bảo trì bỏ quên — anh cầm theo cạy cửa khóa được. Thử tìm cầu chì 30A gần đây coi."));
                    }
                    break;
                case "Lore_0603Notice":
                    AddLore("lore_0603_notice", "Thông báo BQL Hiên Nam: Tạm phong tỏa sảnh tầng 1 & thang máy từ 18:00 — cư dân tự di tản bằng thang bộ.");
                    EnqueueOnce("lore_0603_dlg",
                        new VCLDialogueLine("Mỹ (đọc tờ rơi BQL)", "Từ 18:00 đã khóa thang máy rồi anh ơi... chắc tụi nó tràn vô sảnh sớm hơn tin TV báo nữa."));
                    break;
                case "Lore_0601Msg":
                    AddLore("lore_0601_msg", "Giấy nhắn cửa 0601: \"Nhà đi thang B từ chiều, ai ở lại đừng đập cửa ồn kẻo kéo tụi nhiễm bệnh lên.\"");
                    EnqueueOnce("lore_0601_dlg",
                        new VCLDialogueLine("Thiên", "Hàng xóm căn 0601 khôn quá em ơi, đi đường thang B sớm nên thoát."));
                    break;
                case "Lore_0405Diary":
                    AddLore("lore_0405_diary", "Ghi chú nạn nhân 0405: \"Đừng đụng vết cắn sâu. Sảnh chính tầng 1 đầy người mất kiểm soát — chạy xuống Hầm B1!\"");
                    EnqueueOnce("lore_0405_dlg",
                        new VCLDialogueLine("Mỹ", "Đọc dòng cuối mà lạnh người anh à... hai đứa mình tuyệt đối đừng để bị cắn sâu."));
                    break;
                case "Lore_F3Order":
                    AddLore("lore_f3_order", "Biên bản chốt chặn T3: Tổ bảo vệ kéo bàn ghế chặn Thang A tầng 3 vì dưới tầng 2 tụi nhiễm bệnh đông quá.");
                    EnqueueOnce("lore_f3_dlg",
                        new VCLDialogueLine("Thiên", "Vậy là chính mấy chú bảo vệ chặn Thang A để giữ tầng trên. Đi đường vòng Thang B thôi em."));
                    break;
                case "Lore_B1Card":
                    AddLore("lore_b1_card", "Thẻ bảo trì Hầm B1: Dốc thoát hướng Đông nối thẳng ra đường Nguyễn Việt Hồng; phòng máy phát có can 5L & ống hút.");
                    EnqueueOnce("lore_b1_dlg",
                        new VCLDialogueLine("Mỹ", "Có sơ đồ dốc thoát phía Đông rồi anh! Đổ đủ xăng ô H08 là phóng lên thẳng được!"));
                    break;
                case "Mop0405":
                    EnqueueOnce("prop_mop0405",
                        new VCLDialogueLine("Thiên", "Cây lau nhà cán inox gãy nhẹ — tầm đánh xa (2 m), anh dùng đẩy lùi tụi nó cho em."));
                    break;
                case "Floor3Barricade":
                    if (!Floor3StairABlocked)
                    {
                        Floor3StairABlocked = true;
                        AddJournalNote("f3_blocked", "Tầng 3: Thang A bị chặn bàn ghế & ngập tụi nhiễm bệnh bên dưới — bắt buộc vòng qua hành lang Tầng 3 sang Thang B phía Tây.");
                        EnqueueOnce("f3_barricade",
                            new VCLDialogueLine("Thiên", "CHẾT RỒI em ơi! Thang A từ tầng 3 xuống ngập tụi nhiễm bệnh rồi, còn bị ai chất bàn ghế chặn kín lối!"),
                            new VCLDialogueLine("Mỹ", "Em nghe tiếng tụi nó gầm dưới tầng 2 sát rạt! Không phá rào xuống được đâu — mình vòng qua hành lang tầng 3 tìm Thang thoát hiểm B phía Tây đi anh!"));
                    }
                    break;
                case "Floor3FireCabinet":
                    EnqueueOnce("prop_f3_pccc",
                        new VCLDialogueLine("Thiên", "Tủ PCCC tầng 3 còn nguyên bình chữa cháy đỏ — nặng tay nhưng đập một phát choáng cực lâu."));
                    break;
                case "StairBDoor03":
                    if (!Floor3StairBUnlocked)
                    {
                        Floor3StairBUnlocked = true;
                        AddJournalNote("f3_stairb", "Đã mở cửa Thang bộ B tầng 3 — đường vòng an toàn xuống Tầng 1 và Hầm B1.");
                        EnqueueOnce("f3_stairb_open",
                            new VCLDialogueLine("Mỹ", "Mở được cửa Thang B rồi anh ơi! Lách vô lẹ rồi khép lại — xuống thẳng tầng 1 vòng vô hầm B1!"));
                    }
                    break;
                case "Floor1LobbyOverrun":
                    if (!Floor1LobbyChecked)
                    {
                        Floor1LobbyChecked = true;
                        AddJournalNote("f1_overrun", "Tầng 1: Sảnh kính chính bị vây kín — bắt buộc rẽ xuống cửa thép Hầm B1.");
                        EnqueueOnce("f1_lobby",
                            new VCLDialogueLine("Mỹ", "Trời ơi anh ơi, ngoài cửa kính đại sảnh đông nghẹt luôn! Chú ở căn 0405 nói đúng — rẽ ngay xuống cửa thép hầm B1 đi anh!"));
                    }
                    break;
            }
        }

        public void EnterZone(string zoneId)
        {
            switch (zoneId)
            {
                case "hallway_floor6":
                    if (CurrentBeat == VCLChapter1Beat.C1_A03_ReadyToLeave && PickedKey && PickedPrimaryWeapon)
                    {
                        CurrentBeat = VCLChapter1Beat.C1_B01_Floor6Hallway;
                        EnqueueOnce("b01_hall",
                            new VCLDialogueLine("Thiên", "Cẩn thận nha em. Phía sảnh thang máy có bóng người đứng quay lưng lại."));
                    }
                    break;
                case "stair_a":
                    if (CurrentBeat == VCLChapter1Beat.C1_B01_Floor6Hallway)
                    {
                        CurrentBeat = VCLChapter1Beat.C1_C03_StairwellBlackout;
                        EnqueueOnce("c03_blackout",
                            new VCLDialogueLine("Thiên", "Tủ điện nổ tách! Mất điện tối mù rồi em — bật đèn pin (L), bám ánh xanh LỐI THOÁT xuống tầng 4."));
                    }
                    break;
                case "room_0405":
                    if (CurrentBeat == VCLChapter1Beat.C1_C03_StairwellBlackout)
                    {
                        CurrentBeat = VCLChapter1Beat.C1_C04B_Room0405Tragedy;
                        EnqueueOnce("c04b_enter",
                            new VCLDialogueLine("Mỹ", "Anh ơi, ánh điện thoại vỡ hắt ra từ căn 0405... có tiếng kêu cứu bên trong!"));
                    }
                    break;
                case "floor3_blocked":
                    RecordInteraction("Floor3Barricade");
                    break;
                case "floor1_lobby":
                    RecordInteraction("Floor1LobbyOverrun");
                    break;
                case "basement_b1":
                    if (CurrentBeat == VCLChapter1Beat.C1_C04B_Room0405Tragedy ||
                        CurrentBeat == VCLChapter1Beat.C1_C03_StairwellBlackout)
                    {
                        if (!MetVictim0405)
                        {
                            SkippedRoom0405Warning = true;
                            AddJournalNote("warn_skip_0405",
                                "Cảnh báo (bỏ qua 0405): Bị cắn sâu rất nguy hiểm và sảnh chính đông tụi nhiễm bệnh — ưu tiên xuống thẳng hầm B1.");
                            EnqueueOnce("d01_skip0405_warn",
                                new VCLDialogueLine("Mỹ", "Mình đi thẳng xuống hầm B1, chưa kịp kiểm tra căn 0405... anh nhớ tránh bị cắn và đừng ra sảnh chính đông tụi nhiễm bệnh nha!"));
                        }
                        CurrentBeat = VCLChapter1Beat.C1_D01_BasementH08;
                        EnqueueOnce("d01_enter",
                            new VCLDialogueLine("Thiên", "Tới hầm B1 rồi em. Xe mình đậu ngay ô H08 — lại kiểm tra thử xăng còn bao nhiêu."));
                    }
                    break;
                case "exit_ramp":
                    RecordInteraction("BasementExitRamp");
                    break;
                case "cai_rang_checkpoint":
                    if (CurrentBeat == VCLChapter1Beat.C1_D08_CaiRangBridge && !BridgeCleared)
                    {
                        BridgeCleared = true;
                        CurrentBeat = VCLChapter1Beat.Completed;
                        EnqueueOnce("d08_end",
                            new VCLDialogueLine("Mỹ", "Qua khỏi chốt cầu Cái Răng rồi anh ơi. Phía trước là QL1A..."),
                            new VCLDialogueLine("Thiên", "Ráng lên em, sắp tới hướng cầu Cần Thơ rồi."));
                    }
                    break;
            }
        }

        public void RecordZombieDefeated(string tag)
        {
            if (tag == "0405" && CurrentBeat >= VCLChapter1Beat.C1_C03_StairwellBlackout && !Room0405ZombieDown)
            {
                Room0405ZombieDown = true;
                MetVictim0405 = true;
                AddJournalNote("lore_0405", "Căn 0405: Bị cắn sâu không cứu được — tránh sảnh chính, đi thẳng hầm B1.");
                EnqueueOnce("c04b_after",
                    new VCLDialogueLine("Nạn nhân 0405", "Đừng tới gần tui... bị cắn sâu rồi không cứu được đâu. Dưới sảnh chính đông lắm — xuống thẳng hầm B1!"),
                    new VCLDialogueLine("Mỹ", "Tụi con xin lỗi chú... Nhặt hộp sơ cứu trên bàn rồi xuống hầm đi anh."));
            }
        }

        void TryAdvanceFromA01()
        {
            if (CurrentBeat == VCLChapter1Beat.C1_A01_Home0603Day1 && WatchedNews && StoredWater && CheckedFridge)
            {
                CurrentBeat = VCLChapter1Beat.C1_A02_BaSauNight2;
                EnqueueOnce("a02_knock",
                    new VCLDialogueLine("Hệ thống", "Đêm thứ 2 — Bụp! Cả tòa nhà mất điện hoàn toàn. Có tiếng gõ gấp ngoài cửa chính."),
                    new VCLDialogueLine("Bà Sáu (ngoài cửa)", "Mỹ ơi... cô nghe tiếng người la ngoài thang máy, con còn đèn pin dư không?"),
                    new VCLDialogueLine("Mỹ", "Soi mắt thần cửa chính trước đã anh ơi!"));
            }
        }

        void OpenBaSauChoice()
        {
            ActiveChoice = new VCLChoicePrompt(
                "basau_0604",
                "Bà Sáu (căn 0604) xin đèn pin (bóng tụi nhiễm bệnh ở cuối hành lang):",
                "Đưa đèn pin dự phòng (Pin còn 55% · Nhận Chìa kho B1 + Sơ cứu)",
                "Giữ lại đèn pin (Pin 100% · Phải cạy cửa phòng máy phát ồn 16 m)");
        }

        public bool ChooseOption(int optionIndex)
        {
            if (ActiveChoice == null || optionIndex < 0 || optionIndex >= ActiveChoice.Options.Length)
                return false;
            if (ActiveChoice.Id == "basau_0604")
            {
                GaveFlashlightToBaSau = optionIndex == 0;
                BaSauResolved = true;
                ActiveChoice = null;
                if (GaveFlashlightToBaSau)
                {
                    HasB1Key = true;
                    StartingBatteryPercent = 55f;
                    EnqueueOnce("a02_give",
                        new VCLDialogueLine("Mỹ", "Cô cầm cái đèn phụ này đi, lách sát tường nha cô!"),
                        new VCLDialogueLine("Bà Sáu", "Cám ơn hai đứa! Cầm chìa phòng máy phát hầm B1 với hộp sơ cứu phòng thân đi con."));
                }
                else
                {
                    HasB1Key = false;
                    StartingBatteryPercent = 100f;
                    EnqueueOnce("a02_keep",
                        new VCLDialogueLine("Thiên", "Đèn pin còn mỗi cái này tụi con xuống hầm... cô men theo ánh xanh LỐI THOÁT nha!"),
                        new VCLDialogueLine("Bà Sáu", "Ừ, cô tự lo được... mấy đứa đi cẩn thận."));
                }
                CurrentBeat = VCLChapter1Beat.C1_A03_ReadyToLeave;
                return true;
            }
            return false;
        }

        void AddLore(string key, string note)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(note)) return;
            if (loreKeys.Add(key))
            {
                CollectedLore.Add(key);
                AddJournalNote(key, note);
            }
        }

        void AddJournalNote(string key, string note)
        {
            if (string.IsNullOrEmpty(note)) return;
            if (!string.IsNullOrEmpty(key) && !journalKeys.Add(key)) return;
            if (!JournalNotes.Contains(note)) JournalNotes.Add(note);
        }

        void EnqueueOnce(string key, params VCLDialogueLine[] lines)
        {
            if (!firedDialogue.Add(key)) return;
            foreach (var l in lines) PendingLines.Enqueue(l);
        }

        public VCLCheckpointData SaveCheckpoint()
        {
            return new VCLCheckpointData
            {
                beat = (int)CurrentBeat,
                watchedNews = WatchedNews,
                storedWater = StoredWater,
                checkedFridge = CheckedFridge,
                checkedPeephole = CheckedPeephole,
                pickedKey = PickedKey,
                pickedPrimaryWeapon = PickedPrimaryWeapon,
                gaveFlashlightToBaSau = GaveFlashlightToBaSau,
                hasB1Key = HasB1Key,
                startingBatteryPercent = StartingBatteryPercent,
                baSauResolved = BaSauResolved,
                choseNoisyIronDoor = ChoseNoisyIronDoor,
                room0405ZombieDown = Room0405ZombieDown,
                metVictim0405 = MetVictim0405,
                skippedRoom0405Warning = SkippedRoom0405Warning,
                floor3StairABlocked = Floor3StairABlocked,
                floor3StairBUnlocked = Floor3StairBUnlocked,
                floor1LobbyChecked = Floor1LobbyChecked,
                checkedHeroBikeH08 = CheckedHeroBikeH08,
                openedGeneratorRoom = OpenedGeneratorRoom,
                hasSiphonKit = HasSiphonKit,
                siphonedBike1 = SiphonedBike1,
                siphonedBike2 = SiphonedBike2,
                siphonedCount = SiphonedCount,
                refueledHeroBike = RefueledHeroBike,
                escapedBasement = EscapedBasement,
                hornTriggered = HornTriggered,
                gasFilled = GasFilled,
                bridgeCleared = BridgeCleared,
                hasFloor5Fuse = HasFloor5Fuse,
                floor5PowerRestored = Floor5PowerRestored,
                collectedLore = new List<string>(CollectedLore),
                journalNotes = new List<string>(JournalNotes),
            };
        }

        public void LoadCheckpoint(VCLCheckpointData data)
        {
            if (data == null) return;
            CurrentBeat = (VCLChapter1Beat)Math.Max(0, Math.Min((int)VCLChapter1Beat.Completed, data.beat));
            WatchedNews = data.watchedNews;
            StoredWater = data.storedWater;
            CheckedFridge = data.checkedFridge;
            CheckedPeephole = data.checkedPeephole;
            PickedKey = data.pickedKey;
            PickedPrimaryWeapon = data.pickedPrimaryWeapon;
            GaveFlashlightToBaSau = data.gaveFlashlightToBaSau;
            HasB1Key = data.hasB1Key;
            StartingBatteryPercent = (!float.IsNaN(data.startingBatteryPercent) && !float.IsInfinity(data.startingBatteryPercent) && data.startingBatteryPercent > 0f)
                ? Math.Min(100f, data.startingBatteryPercent)
                : 100f;
            BaSauResolved = data.baSauResolved;
            ChoseNoisyIronDoor = data.choseNoisyIronDoor;
            Room0405ZombieDown = data.room0405ZombieDown;
            MetVictim0405 = data.metVictim0405;
            SkippedRoom0405Warning = data.skippedRoom0405Warning;
            Floor3StairABlocked = data.floor3StairABlocked;
            Floor3StairBUnlocked = data.floor3StairBUnlocked;
            Floor1LobbyChecked = data.floor1LobbyChecked;
            CheckedHeroBikeH08 = data.checkedHeroBikeH08;
            OpenedGeneratorRoom = data.openedGeneratorRoom;
            HasSiphonKit = data.hasSiphonKit;
            SiphonedBike1 = data.siphonedBike1;
            SiphonedBike2 = data.siphonedBike2;
            RefueledHeroBike = data.refueledHeroBike;
            EscapedBasement = data.escapedBasement;
            HornTriggered = data.hornTriggered;
            GasFilled = data.gasFilled;
            BridgeCleared = data.bridgeCleared;
            HasFloor5Fuse = data.hasFloor5Fuse;
            Floor5PowerRestored = data.floor5PowerRestored;
            CollectedLore.Clear();
            loreKeys.Clear();
            if (data.collectedLore != null)
            {
                for (int i = 0; i < data.collectedLore.Count; i++)
                {
                    string lk = data.collectedLore[i];
                    if (!string.IsNullOrEmpty(lk) && loreKeys.Add(lk)) CollectedLore.Add(lk);
                }
            }
            JournalNotes.Clear();
            journalKeys.Clear();
            if (data.journalNotes != null)
            {
                for (int i = 0; i < data.journalNotes.Count; i++)
                {
                    string note = data.journalNotes[i];
                    if (!string.IsNullOrEmpty(note) && !JournalNotes.Contains(note))
                        JournalNotes.Add(note);
                }
            }
            ActiveChoice = (CurrentBeat == VCLChapter1Beat.C1_A02_BaSauNight2 && CheckedPeephole && !BaSauResolved)
                ? new VCLChoicePrompt(
                    "basau_0604",
                    "Bà Sáu (căn 0604) xin đèn pin (bóng tụi nhiễm bệnh ở cuối hành lang):",
                    "Đưa đèn pin dự phòng (Pin còn 55% · Nhận Chìa kho B1 + Sơ cứu)",
                    "Giữ lại đèn pin (Pin 100% · Phải cạy cửa phòng máy phát ồn 16 m)")
                : null;
        }
    }
}
