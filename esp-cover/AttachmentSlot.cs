using System.Collections.Generic;
namespace LocalSpt5Esp;
internal sealed record AttachmentSlot(string Id,string Name,bool Locked,bool Required,string? DefaultTemplate,HashSet<string> Allowed,HashSet<string> Excluded);
