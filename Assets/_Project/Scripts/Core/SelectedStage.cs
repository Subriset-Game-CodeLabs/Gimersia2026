// No scene-object references. FlowSettings is a read-only content definition.
public sealed class SelectedStage
{
    public string Id { get; }
    public string SceneName { get; }
    public int WinCoins { get; }
    public LevelFlowSettings FlowSettings { get; }
    public SelectedStage(string id, string sceneName, int winCoins, LevelFlowSettings flowSettings = null)
    { Id = id; SceneName = sceneName; WinCoins = winCoins; FlowSettings = flowSettings; }
}
