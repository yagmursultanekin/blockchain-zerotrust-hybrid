using System.Numerics;
using Nethereum.ABI.FunctionEncoding.Attributes;
using Nethereum.Contracts;
using Nethereum.RPC.Eth.DTOs;
using Nethereum.Web3;
using Nethereum.Web3.Accounts;

namespace ZeroTrust.Api.Services;

[Function("seal")]
public class SealFunction : FunctionMessage
{
    [Parameter("bytes32", "recordId", 1)]
    public byte[] RecordId { get; set; } = Array.Empty<byte>();

    [Parameter("bytes32", "dataHash", 2)]
    public byte[] DataHash { get; set; } = Array.Empty<byte>();
}

[Function("getRecord")]
public class GetRecordFunction : FunctionMessage
{
    [Parameter("bytes32", "recordId", 1)]
    public byte[] RecordId { get; set; } = Array.Empty<byte>();
}

[FunctionOutput]
public class RecordOutput : IFunctionOutputDTO
{
    [Parameter("bytes32", "dataHash", 1)]
    public byte[] DataHash { get; set; } = Array.Empty<byte>();

    [Parameter("uint256", "sealedAt", 2)]
    public BigInteger SealedAt { get; set; }
}

/// <summary>HashRegistry.seal her cagrildiginda yayinlanan olay (silinen kayit tespiti icin okunur).</summary>
[Event("HashSealed")]
public class HashSealedEvent : IEventDTO
{
    [Parameter("bytes32", "recordId", 1, true)]
    public byte[] RecordId { get; set; } = Array.Empty<byte>();

    [Parameter("bytes32", "dataHash", 2, false)]
    public byte[] DataHash { get; set; } = Array.Empty<byte>();

    [Parameter("uint256", "sealedAt", 3, false)]
    public BigInteger SealedAt { get; set; }

    [Parameter("address", "sealedBy", 4, true)]
    public string SealedBy { get; set; } = "";
}

/// <summary>
/// HashRegistry kontratiyla konusan tek sinif. Ag degisirse (Anvil -> baska ag) yalnizca ayarlar degisir (NFR05).
/// </summary>
public class ChainService
{
    private readonly Web3 _web3;
    private readonly string _registryAddress;

    public ChainService(string rpcUrl, string registryAddress, string writerPrivateKey, int chainId)
    {
        var account = new Account(writerPrivateKey, chainId);
        _web3 = new Web3(account, rpcUrl);
        _registryAddress = registryAddress;
    }

    /// <summary>Kayit kimligini (Guid) kontratin bekledigi 32 baytlik degere cevirir.</summary>
    public static byte[] ToBytes32(Guid id)
    {
        var bytes = new byte[32];
        id.ToByteArray().CopyTo(bytes, 0);
        return bytes;
    }

    /// <summary>ToBytes32'nin tersi: 32 baytlik degerin ilk 16 baytindan Guid uretir.</summary>
    public static Guid FromBytes32(byte[] bytes)
    {
        return new Guid(bytes[..16]);
    }

    /// <summary>Hash'i zincire muhurler, sonra zincirden geri okuyup dogru yazildigini teyit eder.</summary>
    public async Task<(string TxHash, DateTime SealedAtUtc)> SealAsync(Guid recordId, byte[] dataHash)
    {
        var message = new SealFunction { RecordId = ToBytes32(recordId), DataHash = dataHash };

        var handler = _web3.Eth.GetContractTransactionHandler<SealFunction>();
        var receipt = await handler.SendRequestAndWaitForReceiptAsync(_registryAddress, message);

        if (receipt.Status.Value != 1)
        {
            throw new InvalidOperationException("Muhurleme islemi zincirde basarisiz oldu.");
        }

        var onChain = await GetRecordAsync(recordId);
        if (onChain.SealedAtUtc is null || !onChain.DataHash.SequenceEqual(dataHash))
        {
            throw new InvalidOperationException("Zincirden okunan hash, yazilan hash ile eslesmiyor.");
        }

        return (receipt.TransactionHash, onChain.SealedAtUtc.Value);
    }

    /// <summary>Zincirdeki son hash ve muhur zamanini okur (kayit yoksa zaman null doner).</summary>
    public async Task<(byte[] DataHash, DateTime? SealedAtUtc)> GetRecordAsync(Guid recordId)
    {
        var message = new GetRecordFunction { RecordId = ToBytes32(recordId) };

        var output = await _web3.Eth.GetContractQueryHandler<GetRecordFunction>()
            .QueryDeserializingToObjectAsync<RecordOutput>(message, _registryAddress);

        DateTime? sealedAt = output.SealedAt.IsZero
            ? null
            : DateTimeOffset.FromUnixTimeSeconds((long)output.SealedAt).UtcDateTime;

        return (output.DataHash, sealedAt);
    }

    /// <summary>
    /// Zincirde en az bir kez muhurlenmis tum kayit kimliklerini olay gunlugunden okur.
    /// Silinen kayit tespiti, bu kumeyle SQL'deki satirlari karsilastirir.
    /// </summary>
    public async Task<HashSet<Guid>> GetSealedRecordIdsAsync()
    {
        var evt = _web3.Eth.GetEvent<HashSealedEvent>(_registryAddress);
        var filter = evt.CreateFilterInput(BlockParameter.CreateEarliest(), BlockParameter.CreateLatest());
        var logs = await evt.GetAllChangesAsync(filter);

        var ids = new HashSet<Guid>();
        foreach (var log in logs)
        {
            if (log.Event.RecordId.Length >= 16)
            {
                ids.Add(FromBytes32(log.Event.RecordId));
            }
        }

        return ids;
    }
}