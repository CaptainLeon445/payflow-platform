using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;

namespace Wallet.Api.Common.Persistence;
public class WalletDBContext(DbContextOptions<WalletDBContext> options) : DbContext(options)
{

}