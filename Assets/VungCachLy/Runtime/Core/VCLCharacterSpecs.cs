namespace VungCachLy.Core
{
    /// <summary>
    /// Standard character physical dimensions and gameplay traits for Chapter 1.
    /// Pure C# (no UnityEngine dependency) so both Unity 6 and dotnet unit tests share one source.
    /// </summary>
    public sealed class VCLCharacterSpec
    {
        public int PlayerId { get; }
        public string CodeName { get; }
        public string DisplayName { get; }
        public string Occupation { get; }
        public string SignatureSkill { get; }
        public float StandingHeight { get; }
        public float StandEyeOffset { get; }
        public float SeatEyeOffset { get; }
        public float CapsuleHeight { get; }
        public float VisualScale { get; }
        public float MaxHp { get; }
        public float MaxStamina { get; }
        public float WalkSpeed { get; }
        public float RunSpeed { get; }
        public float HearingBonus { get; }

        public VCLCharacterSpec(
            int playerId,
            string codeName,
            string displayName,
            string occupation,
            string signatureSkill,
            float standingHeight,
            float standEyeOffset,
            float seatEyeOffset,
            float capsuleHeight,
            float visualScale,
            float maxHp,
            float maxStamina,
            float walkSpeed,
            float runSpeed,
            float hearingBonus)
        {
            PlayerId = playerId;
            CodeName = codeName;
            DisplayName = displayName;
            Occupation = occupation;
            SignatureSkill = signatureSkill;
            StandingHeight = standingHeight;
            StandEyeOffset = standEyeOffset;
            SeatEyeOffset = seatEyeOffset;
            CapsuleHeight = capsuleHeight;
            VisualScale = visualScale;
            MaxHp = maxHp;
            MaxStamina = maxStamina;
            WalkSpeed = walkSpeed;
            RunSpeed = runSpeed;
            HearingBonus = hearingBonus;
        }

        public static readonly VCLCharacterSpec Thien = new VCLCharacterSpec(
            playerId: 1,
            codeName: "thien",
            displayName: "Thiên",
            occupation: "Kỹ sư IT (Cần Thơ)",
            signatureSkill: "Tìm lối",
            standingHeight: 1.77f,
            standEyeOffset: 1.65f,
            seatEyeOffset: 0.86f,
            capsuleHeight: 1.72f,
            visualScale: 1.0f,
            maxHp: 100f,
            maxStamina: 100f,
            walkSpeed: 2.3f,
            runSpeed: 4.5f,
            hearingBonus: 1.0f);

        public static readonly VCLCharacterSpec My = new VCLCharacterSpec(
            playerId: 2,
            codeName: "my",
            displayName: "Mỹ",
            occupation: "Kinh doanh TMĐT (Cần Thơ)",
            signatureSkill: "Lắng nghe",
            standingHeight: 1.53f,
            standEyeOffset: 1.42f,
            seatEyeOffset: 0.78f,
            capsuleHeight: 1.50f,
            visualScale: 0.865f,
            maxHp: 95f,
            maxStamina: 110f,
            walkSpeed: 2.35f,
            runSpeed: 4.65f,
            hearingBonus: 1.45f);

        public static VCLCharacterSpec ForPlayerId(int playerId) => playerId == 2 ? My : Thien;
    }
}
