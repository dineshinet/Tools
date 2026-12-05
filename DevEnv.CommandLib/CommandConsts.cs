namespace DevEnv.CommandLib
{
    public static class CommandConsts 
    {
        public const string CommandSuffix = "Command";

        public const char KerlybraceOpenChar = '{';
        public const char KerlybraceCloseChar = '}';

        // Cleanup Commands
        public const string DeleteOutputDirectoriesCommand = "CleanUp";  //Cleanup |  D:\Source\GIT\Plugins\Defect
        public const string DeleteUnusedNugetPackagesCommand = "CleanUpNuget"; //CleanUpNuget |  D:\Source\GIT\Plugins\Defect
        // Development Tools Commands
        public const string SqlScriptExecuteCommand = "SQLScriptExecute";//SQLScriptExecute | Data Source=<server>;Initial Catalog=<database>;User ID=<user>;Password=<password>;Trust Server Certificate=True; | "D:\SQLServerScripts"
    }
}
