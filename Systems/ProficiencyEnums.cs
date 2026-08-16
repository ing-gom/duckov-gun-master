namespace GunMaster.Systems
{
    /// <summary>
    /// 숙련도 단계 열거형
    /// </summary>
    public enum ProficiencyStage
    {
        None = 0,      // 아직 단계 미도달
        Beginner = 1,  // 0~20%
        Expert = 2,    // 20~50%
        Pro = 3,       // 50~75%
        Master = 4     // 75~100%
    }
}

