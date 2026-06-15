using System.Windows;

namespace git可视化.Services;

public interface IDialogService
{
    string? PickFolder(string? description = null);

    string? PickFile(string? filter = null, string? description = null);

    string? SaveFile(string? filter = null, string? defaultName = null);

    bool Confirm(string message, string title = "确认");

    bool ConfirmDanger(string message, string title = "危险操作");

    void Inform(string message, string title = "提示");

    void Error(string message, string title = "错误");

    string? Prompt(string message, string defaultValue = "", string title = "输入");

    (string name, string email)? PromptIdentity(string defaultName, string defaultEmail);

    /// <summary>弹出凭据输入对话框（用户名 + Token）。返回 null 表示用户取消。</summary>
    (string username, string token)? PromptCredential(string host, string defaultUsername = "");
}
