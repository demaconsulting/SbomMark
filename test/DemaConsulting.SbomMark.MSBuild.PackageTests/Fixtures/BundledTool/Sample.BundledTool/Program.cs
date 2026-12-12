using Microsoft.Extensions.Logging.Abstractions;

Console.WriteLine(Sample.BundledLib.Formatter.Format(NullLogger.Instance.GetType().Name));
