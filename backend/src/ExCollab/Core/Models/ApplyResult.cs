namespace ExCollab.Core.Models;

// the sender of a push gets one error for all rejected elements, so the
// first reason is enough; Seq is the newest frame that carries one of them
public sealed record ApplyResult(
    int ChangedCount,
    int RejectedCount,
    ElementRejection? FirstRejection,
    long Seq);
