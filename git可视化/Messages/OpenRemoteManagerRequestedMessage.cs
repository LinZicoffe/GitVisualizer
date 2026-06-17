namespace GitVisualizer.Messages;

/// <summary>
/// 用户在侧栏点「远程管理」时由 <c>RepositorySidebarViewModel</c> 广播，
/// <c>MainViewModel</c> 订阅后打开远程管理对话框。
/// <para>替代原先 Sidebar → MainViewModel.OpenRemoteManagerAsync 的父级直接调用，
/// 消除 Sidebar 对具体 MainViewModel 类型的反向依赖（P1-2 架构整改）。</para>
/// <para>无载荷标记消息，定义为空密封类。CommunityToolkit Messenger 支持任意类型作消息。</para>
/// </summary>
public sealed record OpenRemoteManagerRequestedMessage;
