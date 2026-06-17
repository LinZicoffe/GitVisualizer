using CommunityToolkit.Mvvm.Messaging.Messages;
using GitVisualizer.Models;

namespace GitVisualizer.Messages;

/// <summary>
/// 用户在历史列表选中一个提交时由 <c>HistoryViewModel</c> 广播，
/// <c>CommitDetailViewModel</c> 订阅后加载详情。
/// <para>替代原先 History → MainViewModel.SelectCommit → CommitDetail.ShowAsync 的父级中转，
/// 消除 History 对具体 MainViewModel 类型的反向依赖（P1-2 架构整改）。</para>
/// <para>继承 <see cref="ValueChangedMessage{T}"/>：携带选中的 CommitModel。</para>
/// </summary>
public sealed class CommitSelectedMessage : ValueChangedMessage<CommitModel>
{
    public CommitSelectedMessage(CommitModel value) : base(value) { }
}
