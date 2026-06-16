namespace GitVisualizer.Models;

/// <summary>标签显示模型。</summary>
public sealed class TagModel
{
    public string Name { get; init; } = string.Empty;

    /// <summary>是否为附注标签（带签名说明）。轻量标签=false。</summary>
    public bool IsAnnotated { get; init; }

    /// <summary>标签指向的提交 SHA。</summary>
    public string TargetSha { get; init; } = string.Empty;

    /// <summary>附注标签的消息；轻量标签为空。</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>打标签者（仅附注标签）。</summary>
    public string? TaggerName { get; init; }

    public DateTimeOffset? Date { get; init; }
}
