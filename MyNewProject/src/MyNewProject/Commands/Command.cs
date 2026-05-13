using System.Management.Automation;

namespace MyNewProject
{
    [Cmdlet(VerbsLifecycle.Invoke, "MyNewProject")]
    [OutputType(typeof(string))]
    public class InvokeMyNewProjectCommand : PSCmdlet
    {
        [Parameter(Mandatory = true, ParameterSetName = "Shared")]
        public SwitchParameter UseSharedDependency { get; set; }

        [Parameter(Mandatory = true, ParameterSetName = "Local")]
        public SwitchParameter UseLocalDependency { get; set; }

        protected override void EndProcessing()
        {
            switch (ParameterSetName)
            {
                case "Shared":
                    WriteObject(Shared.Dependency.GetNextGreeting());
                    break;
                case "Local":
                    WriteObject(LocalDependency.GetMessage());
                    break;
                default:
                    throw new System.InvalidOperationException("Unreachable parameter set.");
            }
        }
    }
}
