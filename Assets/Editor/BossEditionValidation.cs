// 배포할 씬을 다시 만든 뒤 같은 씬으로 전체 플레이 검사
public static class BossEditionValidation
{
    public static void Run()
    {
        BossEditionBuilder.Build();
        AdvancedDungeonValidation.Run();
    }
}
