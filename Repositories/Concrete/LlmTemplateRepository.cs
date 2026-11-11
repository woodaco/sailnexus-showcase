using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.LlmTemplates;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using System.Linq.Expressions;

namespace SailNexus.Repositories.Concrete
{
    /// <summary>
    /// Production-ready repository implementation for LLM template operations.
    /// Split into partial classes by responsibility under Repositories/Concrete/LlmTemplates/.
    /// </summary>
    public partial class LlmTemplateRepository : GenericRepository<LlmGeneratedTemplate>, ILlmTemplateRepository
    {
        private readonly ILogger<LlmTemplateRepository> _logger;

        public LlmTemplateRepository(SailboatNexusContext context, ILogger<LlmTemplateRepository> logger) : base(context)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }
    }
}
