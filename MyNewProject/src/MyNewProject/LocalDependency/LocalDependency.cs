namespace MyNewProject
{
    public class LocalDependency
    {
        public static string GetMessage()
        {
            string msg = Shared.Dependency.GetNextGreeting();
            return $"From <LocalDependency>: {msg}";
        }
    }
}
