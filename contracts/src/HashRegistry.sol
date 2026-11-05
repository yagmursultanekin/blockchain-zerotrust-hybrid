// SPDX-License-Identifier: MIT
pragma solidity ^0.8.24;

/// @title HashRegistry
/// @notice Kurumsal kayitlarin SHA-256 ozetlerini (hash) zincire muhurler ve dogrular.
contract HashRegistry {
    struct Record {
        bytes32 dataHash; // SHA-256 dijital parmak izi
        uint256 sealedAt; // Muhurlenme zamani (Unix time)
    }

    /// @notice Muhurleme yetkisine sahip tek cuzdan (API cuzdani)
    address public immutable writer;

    mapping(bytes32 => Record) private records;

    event HashSealed(
        bytes32 indexed recordId,
        bytes32 dataHash,
        uint256 sealedAt,
        address indexed sealedBy
    );

    error NotWriter();
    error EmptyHash();
    error ZeroAddress();

    modifier onlyWriter() {
        if (msg.sender != writer) revert NotWriter();
        _;
    }

    constructor(address _writer) {
        if (_writer == address(0)) revert ZeroAddress();
        writer = _writer;
    }

    /// @notice Bir kaydin hash'ini zincire muhurler (yeni kayit veya guncelleme)
    function seal(bytes32 recordId, bytes32 dataHash) external onlyWriter {
        if (dataHash == bytes32(0)) revert EmptyHash();

        records[recordId] = Record(dataHash, block.timestamp);

        emit HashSealed(recordId, dataHash, block.timestamp, msg.sender);
    }

    /// @notice Zincirdeki hash ile verilen hash ayni mi? (Zero Trust dogrulamasi)
    function verify(bytes32 recordId, bytes32 dataHash) external view returns (bool) {
        Record storage r = records[recordId];
        return r.sealedAt != 0 && r.dataHash == dataHash;
    }

    /// @notice Bir kaydin zincirdeki son hash'ini ve muhur zamanini dondurur
    function getRecord(bytes32 recordId)
        external
        view
        returns (bytes32 dataHash, uint256 sealedAt)
    {
        Record storage r = records[recordId];
        return (r.dataHash, r.sealedAt);
    }
}
