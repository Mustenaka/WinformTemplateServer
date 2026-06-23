namespace WinformTemplateServer.Requests;

public sealed class DemoNoteRequest
{
    public int? Id { get; set; }

    public string? Title { get; set; }

    public string? Content { get; set; }

    public bool Pinned { get; set; }
}
