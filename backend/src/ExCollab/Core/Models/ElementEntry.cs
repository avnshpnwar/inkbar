namespace ExCollab.Core.Models;

// one Excalidraw element: the five fields the backend reads, plus the element's
// exact UTF-8 JSON, which is never parsed further or rewritten
public sealed record ElementEntry(
    string ElementId,
    int Version,
    long VersionNonce,
    bool IsDeleted,
    string? FileId,
    byte[] Data);
