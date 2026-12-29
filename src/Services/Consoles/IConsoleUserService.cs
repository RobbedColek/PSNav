using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PSNav.Models.Common;
using PSNav.Models.Consoles;

namespace PSNav.Services.Consoles;

public interface IConsoleUserService
{
    Task<IReadOnlyList<ConsoleUserInfo>> ReadUsersAsync(string ipAddress, int port,
        IProgress<ProgressReport>? progress = null);
}
