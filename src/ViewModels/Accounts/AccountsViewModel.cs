using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ColekUI.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using PSNav.Models.Accounts;
using PSNav.Models.Common;
using PSNav.Models.Messages;
using PSNav.Repositories.Accounts;
using PSNav.Repositories.Consoles;
using PSNav.Services.Accounts;

namespace PSNav.ViewModels.Accounts;

public sealed partial class AccountsViewModel(IAccountsRepository accountRepository, IAccountService accountService,
    IConsolesRepository consolesRepository)
    : ViewModelBase, IBusyState
{
    public ObservableCollection<Account> Accounts { get; } = [];

    [ObservableProperty] private Account? _selectedAccount;

    [ObservableProperty] private bool _isSynchronizing;

    [ObservableProperty] private string _syncStatus = string.Empty;

    [ObservableProperty] private double _syncProgress;

    bool IBusyState.IsBusy => IsSynchronizing;

    string? IBusyState.BusyText => SyncStatus;

    double? IBusyState.BusyProgress => SyncProgress / 100;

    [RelayCommand]
    private void LoadAccounts()
    {
        if (Accounts.Count > 0) return;
        RefreshAccounts();
    }

    private void RefreshAccounts()
    {
        Accounts.Clear();

        foreach (Account account in accountRepository.GetAll())
        {
            Accounts.Add(account);
        }
    }

    private void RefreshAccountsAndLinkProfiles()
    {
        RefreshAccounts();
        if (consolesRepository.LinkDetectedProfiles() > 0)
            WeakReferenceMessenger.Default.Send(new ConsolesChangedMessage());
    }

    public void SaveAccount(Account account)
    {
        accountRepository.Upsert(account);
        RefreshAccountsAndLinkProfiles();
        WeakReferenceMessenger.Default.Send(new AccountAddedMessage());
    }

    public string GenerateOfflineAccountId()
    {
        var accounts = accountRepository.GetAll();
        long maxId = -1;
        const string prefix = "DEADBEEF";

        foreach (Account account in accounts)
        {
            if (!account.AccountId.StartsWith(prefix) || account.AccountId.Length != 16) continue;
            if (!long.TryParse(account.AccountId.AsSpan(prefix.Length), System.Globalization.NumberStyles.HexNumber,
                    null, out long currentId)) continue;
            if (currentId <= maxId) continue;
            maxId = currentId;
        }

        return $"{prefix}{maxId + 1:X8}";
    }

    public void UpdateAccount(Account account)
    {
        accountRepository.Update(account);

        RefreshAccountsAndLinkProfiles();
        WeakReferenceMessenger.Default.Send(new AccountUpdatedMessage());
    }

    [RelayCommand]
    public void DeleteAccount(Account account) => DeleteAccounts([account]);

    public void DeleteAccounts(IReadOnlyList<Account> accounts)
    {
        if (accounts.Count == 0)
            return;

        bool accountsDeleted = false;

        try
        {
            foreach (Account account in accounts)
            {
                accountRepository.Delete(account.AccountId);
                accountsDeleted = true;
            }
        }
        finally
        {
            if (accountsDeleted)
            {
                RefreshAccountsAndLinkProfiles();
                WeakReferenceMessenger.Default.Send(new AccountDeletedMessage());
            }
        }
    }

    [RelayCommand]
    private async Task SynchronizeAsync()
    {
        if (IsSynchronizing)
            return;

        var accounts = accountRepository.GetAll();

        if (accounts.Count == 0)
            return;

        IsSynchronizing = true;
        SyncProgress = 0;

        try
        {
            for (int i = 0; i < accounts.Count; i++)
            {
                Account account = accounts[i];
                if (!account.HasNpssoToken || account.IsTokenExpired)
                {
                    continue;
                }

                var accountPrefix = accounts.Count > 1 ? $"[{i + 1}/{accounts.Count}] " : string.Empty;

                var progress = new Progress<ProgressReport>(report =>
                {
                    SyncStatus = $"{accountPrefix}{account.OnlineId ?? account.AccountId}: {report.Status}";
                    SyncProgress = (double)i / accounts.Count * 100;
                });

                try
                {
                    await accountService.SynchronizeAccountEntitlementsAsync(account, null, progress);

                    account.LastSynchronization = DateTimeOffset.Now;
                    accountRepository.Update(account);
                }
                catch
                {
                    account.NpssoTokenExpiration = DateTimeOffset.Now;
                    accountRepository.Update(account);
                }
            }

            SyncStatus = "Synchronization completed.";
            SyncProgress = 100;
            await Task.Delay(1000);
        }
        finally
        {
            IsSynchronizing = false;
            SyncStatus = string.Empty;
            RefreshAccounts();
        }

        WeakReferenceMessenger.Default.Send(new AccountsSynchronizedMessage());
    }
}