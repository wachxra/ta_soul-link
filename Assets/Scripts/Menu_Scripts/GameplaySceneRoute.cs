using UnityEngine.SceneManagement;

public static class GameplaySceneRoute
{
    public static string Family(string scene)
    {
        if (scene == "Before_Level01" || scene == "Before_Level02") return "Before_";
        if (scene == "Final_Level01" || scene == "Final_Level02") return "Final_";
        if (scene == "Level01" || scene == "Level02") return "";
        return null;
    }
    public static bool IsGameplay(string scene) => Family(scene) != null;
    public static string Resolve(string destination)
    {
        string family = Family(SceneManager.GetActiveScene().name);
        if (family == null) return destination;
        if (destination == "Level01" || destination == "Before_Level01" || destination == "Final_Level01") return family + "Level01";
        if (destination == "Level02" || destination == "Before_Level02" || destination == "Final_Level02") return family + "Level02";
        return destination;
    }
}
