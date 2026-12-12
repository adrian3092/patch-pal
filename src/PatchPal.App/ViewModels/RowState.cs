namespace PatchPal.App.ViewModels;

/// <summary>Waiting: downloaded, but Windows holds the update until the app closes.</summary>
public enum RowState { Idle, Updating, Succeeded, Failed, Waiting }
