using SailNexus.Engines.Abstract;
using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Engines.Concrete;

public partial class DocumentationEngine : IDocumentationEngine
{
    private readonly IDocumentationRepository _repository;
    private readonly IUserService _userService;
    private readonly ILogger<DocumentationEngine> _logger;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    /// <summary>
    /// File existence check delegate - defaults to File.Exists but can be overridden for testing.
    /// Callers can inject a custom implementation to avoid direct file system I/O in the engine.
    /// </summary>
    internal Func<string, bool> FileExistsCheck { get; set; } = File.Exists;

    /// <summary>
    /// File deletion delegate - defaults to File.Delete but can be overridden for testing.
    /// Callers can inject a custom implementation to avoid direct file system I/O in the engine.
    /// </summary>
    internal Action<string> FileDeleteAction { get; set; } = File.Delete;

    public DocumentationEngine(
        IDocumentationRepository repository,
        IUserService userService,
        ILogger<DocumentationEngine> logger,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _repository = repository;
        _userService = userService;
        _logger = logger;
        _configuration = configuration;
        _environment = environment;
    }

}
