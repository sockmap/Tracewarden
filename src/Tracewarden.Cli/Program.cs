using Tracewarden.Cli;

Console.OutputEncoding = System.Text.Encoding.UTF8;
return new CommandLine(Console.Out, Console.Error, TimeProvider.System).Run(args);
