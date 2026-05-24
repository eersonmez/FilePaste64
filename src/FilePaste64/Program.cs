namespace FilePaste64;

public static class Program
{
    public static int Main(string[] args)
    {
        ConsoleConnector.AttachToParentIfAvailable();

        var app = new CommandApp(
            new WindowsClipboard(),
            new UserInterface(Console.Out, Console.Error),
            new ExplorerRegistryInstaller(),
            Console.Out,
            Console.Error);

        return app.Run(args);
    }
}
