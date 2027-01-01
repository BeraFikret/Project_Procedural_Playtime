using System.Runtime.CompilerServices;

// Testler iç sınıfları (LampOutage gibi) doğrudan sınar.
[assembly: InternalsVisibleTo("ProjectProceduralPlaytime.Tests.PlayMode")]
[assembly: InternalsVisibleTo("ProjectProceduralPlaytime.Tests.EditMode")]
