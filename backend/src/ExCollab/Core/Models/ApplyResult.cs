namespace ExCollab.Core.Models;

// the sender of a push gets one error for all rejected elements, so the
// first reason is enough
public sealed record ApplyResult(
    int ChangedCount,
    int RejectedCount,
    ElementRejection? FirstRejection);
