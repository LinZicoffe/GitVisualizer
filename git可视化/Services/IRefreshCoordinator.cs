namespace GitVisualizer.Services;

/// <summary>
/// 刷新协调器抽象：子 ViewModel 通过它请求刷新主数据快照，而非反向持有
/// 具体的 <c>MainViewModel</c>（解除双向强耦合，参 P1-2 架构整改）。
/// <para>实现方：<see cref="ViewModels.MainViewModel"/>（转发到 RefreshAllAsync）。
/// 保留 <see cref="System.Threading.Tasks.Task"/> 返回值，让调用方可 <c>await</c>
/// 刷新完成，不丢失原 <c>await _parent.RefreshAllAsync()</c> 的同步语义。</para>
/// </summary>
public interface IRefreshCoordinator
{
    /// <summary>触发一次完整刷新（后台 Git I/O → 各区域 ApplySnapshot）。</summary>
    Task RefreshAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 应用级取消令牌（App 关闭时 Cancel）。供子 ViewModel 的长操作（fetch/push 等）
    /// 复用，确保关闭流程能及时取消后台任务，避免访问已释放资源。
    /// </summary>
    CancellationToken CancellationToken { get; }
}
