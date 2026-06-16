namespace GitVisualizer.Services;

public class GitServiceException : Exception
{
    public GitServiceException(string message) : base(message) { }
    public GitServiceException(string message, Exception inner) : base(message, inner) { }
}

public class GitEmptyRepositoryException : GitServiceException
{
    public GitEmptyRepositoryException() : base("仓库为空，没有任何提交。") { }
}

public class GitNoRepositoryOpenException : GitServiceException
{
    public GitNoRepositoryOpenException() : base("尚未打开任何 Git 仓库。") { }
}
