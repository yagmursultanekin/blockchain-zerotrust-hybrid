using System.Numerics;
using Nethereum.ABI.FunctionEncoding.Attributes;
using Nethereum.Contracts;
using Nethereum.RPC.Eth.DTOs;
using Nethereum.Web3;
using Nethereum.Web3.Accounts;

namespace ZeroTrust.Api.Services;

[Function("submitRequest")]
public class SubmitRequestFunction : FunctionMessage
{
    [Parameter("uint8", "actionType", 1)]
    public BigInteger ActionType { get; set; }

    [Parameter("bytes32", "actionHash", 2)]
    public byte[] ActionHash { get; set; } = Array.Empty<byte>();
}

[Function("approve")]
public class ApproveFunction : FunctionMessage
{
    [Parameter("uint256", "id", 1)]
    public BigInteger Id { get; set; }
}

[Function("hasApproved", "bool")]
public class HasApprovedFunction : FunctionMessage
{
    [Parameter("uint256", "id", 1)]
    public BigInteger Id { get; set; }

    [Parameter("address", "admin", 2)]
    public string Admin { get; set; } = "";
}

[Function("isAdmin", "bool")]
public class IsAdminFunction : FunctionMessage
{
    [Parameter("address", "account", 1)]
    public string Account { get; set; } = "";
}

[Event("RequestSubmitted")]
public class RequestSubmittedEvent : IEventDTO
{
    [Parameter("uint256", "id", 1, true)]
    public BigInteger Id { get; set; }

    [Parameter("uint8", "actionType", 2, false)]
    public BigInteger ActionType { get; set; }

    [Parameter("bytes32", "actionHash", 3, false)]
    public byte[] ActionHash { get; set; } = Array.Empty<byte>();

    [Parameter("address", "proposer", 4, true)]
    public string Proposer { get; set; } = "";
}

[Event("RequestApproved")]
public class RequestApprovedEvent : IEventDTO
{
    [Parameter("uint256", "id", 1, true)]
    public BigInteger Id { get; set; }

    [Parameter("address", "admin", 2, true)]
    public string Admin { get; set; } = "";

    [Parameter("uint256", "approvalCount", 3, false)]
    public BigInteger ApprovalCount { get; set; }
}

[Event("RequestExecuted")]
public class RequestExecutedEvent : IEventDTO
{
    [Parameter("uint256", "id", 1, true)]
    public BigInteger Id { get; set; }

    [Parameter("uint8", "actionType", 2, false)]
    public BigInteger ActionType { get; set; }

    [Parameter("bytes32", "actionHash", 3, false)]
    public byte[] ActionHash { get; set; } = Array.Empty<byte>();
}

/// <summary>Bir yoneticinin e-postasi ile zincirdeki cuzdani.</summary>
public record AdminWallet(string Email, string Address, Account Account);

/// <summary>
/// MultiSigAdmin kontratiyla konusan sinif. Prototipte yonetici imzalari bu servis tarafindan atilir;
/// gercek ortamda imza istemci cuzdaninda (donanim cuzdani, MetaMask) atilmalidir (Tartisma: kisitlamalar).
/// </summary>
public class MultiSigService
{
    public const int RequiredApprovals = 3;

    private readonly string _rpcUrl;
    private readonly string _address;
    private readonly IReadOnlyList<AdminWallet> _admins;

    public MultiSigService(
        string rpcUrl,
        string multiSigAddress,
        IEnumerable<(string Email, string PrivateKey)> admins,
        int chainId)
    {
        _rpcUrl = rpcUrl;
        _address = multiSigAddress;
        _admins = admins
            .Select(a =>
            {
                var account = new Account(a.PrivateKey.Trim(), chainId);
                return new AdminWallet(a.Email.Trim(), account.Address, account);
            })
            .ToList();
    }

    public IReadOnlyList<AdminWallet> Admins => _admins;

    public AdminWallet? FindAdmin(string? email)
    {
        return _admins.FirstOrDefault(a => string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase));
    }

    private Web3 ReadWeb3() => new Web3(_rpcUrl);

    private Web3 WriteWeb3(AdminWallet admin) => new Web3(admin.Account, _rpcUrl);

    /// <summary>Ayarlardaki cuzdanlarin kontratta gercekten yonetici oldugunu dogrular.</summary>
    public async Task<List<string>> ValidateAsync()
    {
        var problems = new List<string>();
        var web3 = ReadWeb3();

        foreach (var admin in _admins)
        {
            var ok = await web3.Eth.GetContractQueryHandler<IsAdminFunction>()
                .QueryAsync<bool>(_address, new IsAdminFunction { Account = admin.Address });
            if (!ok)
            {
                problems.Add($"{admin.Email} cüzdanı ({admin.Address}) kontratta yönetici olarak tanımlı değil.");
            }
        }

        return problems;
    }

    /// <summary>Kritik islem talebini zincirde acar; zincirdeki talep numarasini dondurur.</summary>
    public async Task<(BigInteger Id, string TxHash)> SubmitAsync(AdminWallet admin, int actionType, byte[] actionHash)
    {
        var handler = WriteWeb3(admin).Eth.GetContractTransactionHandler<SubmitRequestFunction>();
        var receipt = await handler.SendRequestAndWaitForReceiptAsync(
            _address,
            new SubmitRequestFunction { ActionType = actionType, ActionHash = actionHash });

        if (receipt.Status.Value != 1)
        {
            throw new InvalidOperationException("Talep acma islemi zincirde basarisiz oldu.");
        }

        var evt = receipt.DecodeAllEvents<RequestSubmittedEvent>().FirstOrDefault()
            ?? throw new InvalidOperationException("Talep olayi islem kaydinda bulunamadi.");

        return (evt.Event.Id, receipt.TransactionHash);
    }

    /// <summary>Talebi, verilen yoneticinin cuzdaniyla onaylar.</summary>
    public async Task<(string TxHash, int ApprovalCount, bool Executed)> ApproveAsync(AdminWallet admin, BigInteger id)
    {
        var handler = WriteWeb3(admin).Eth.GetContractTransactionHandler<ApproveFunction>();
        var receipt = await handler.SendRequestAndWaitForReceiptAsync(_address, new ApproveFunction { Id = id });

        if (receipt.Status.Value != 1)
        {
            throw new InvalidOperationException("Onay islemi zincirde basarisiz oldu.");
        }

        var approved = receipt.DecodeAllEvents<RequestApprovedEvent>().FirstOrDefault();
        var executed = receipt.DecodeAllEvents<RequestExecutedEvent>().Any();

        return (receipt.TransactionHash, approved is null ? 0 : (int)approved.Event.ApprovalCount, executed);
    }

    public async Task<List<AdminWallet>> GetApproversAsync(BigInteger id)
    {
        var web3 = ReadWeb3();
        var result = new List<AdminWallet>();

        foreach (var admin in _admins)
        {
            var approved = await web3.Eth.GetContractQueryHandler<HasApprovedFunction>()
                .QueryAsync<bool>(_address, new HasApprovedFunction { Id = id, Admin = admin.Address });
            if (approved)
            {
                result.Add(admin);
            }
        }

        return result;
    }

    /// <summary>Talep acilirken zincire yazilan islem ozetini olay gunlugunden okur.</summary>
    public async Task<byte[]?> GetSubmittedActionHashAsync(BigInteger id)
    {
        var evt = ReadWeb3().Eth.GetEvent<RequestSubmittedEvent>(_address);
        var filter = evt.CreateFilterInput(BlockParameter.CreateEarliest(), BlockParameter.CreateLatest());
        var logs = await evt.GetAllChangesAsync(filter);

        return logs.FirstOrDefault(l => l.Event.Id == id)?.Event.ActionHash;
    }

        /// <summary>Zincirin son blok numarasını döndürür.</summary>
    public async Task<long> GetLatestBlockAsync()
    {
        var n = await ReadWeb3().Eth.Blocks.GetBlockNumber.SendRequestAsync();
        return (long)n.Value;
    }

    /// <summary>Verilen blok aralığındaki RequestExecuted olaylarını blok sırasına göre okur.</summary>
    public async Task<List<(BigInteger Id, byte[] ActionHash)>> GetExecutedAsync(long fromBlock, long toBlock)
    {
        var evt = ReadWeb3().Eth.GetEvent<RequestExecutedEvent>(_address);
        var filter = evt.CreateFilterInput(
            new BlockParameter((ulong)fromBlock),
            new BlockParameter((ulong)toBlock));
        var logs = await evt.GetAllChangesAsync(filter);

        return logs
            .OrderBy(l => l.Log.BlockNumber.Value)
            .ThenBy(l => l.Log.LogIndex.Value)
            .Select(l => (l.Event.Id, l.Event.ActionHash))
            .ToList();
    }
}