// SPDX-License-Identifier: MIT
pragma solidity ^0.8.24;

/// @title MultiSigAdmin
/// @notice 4 yoneticiden en az 3'unun onayini gerektiren kritik islem kontrati (3/4 Multi-Sig).
contract MultiSigAdmin {
    uint256 public constant ADMIN_COUNT = 4;
    uint256 public constant REQUIRED_APPROVALS = 3;

    enum ActionType {
        BulkDelete,
        PermissionChange,
        SchemaChange
    }

    struct Transaction {
        ActionType actionType;
        bytes32 actionHash; // Islemin ayrintilarinin SHA-256 ozeti (veri zincire yazilmaz)
        address proposer;
        uint256 approvalCount;
        bool executed;
    }

    mapping(address => bool) public isAdmin;
    mapping(uint256 => mapping(address => bool)) public hasApproved;
    Transaction[] private transactions;

    event RequestSubmitted(
        uint256 indexed id,
        ActionType actionType,
        bytes32 actionHash,
        address indexed proposer
    );
    event RequestApproved(uint256 indexed id, address indexed admin, uint256 approvalCount);
    event RequestExecuted(uint256 indexed id, ActionType actionType, bytes32 actionHash);

    error NotAdmin();
    error ZeroAddress();
    error DuplicateAdmin();
    error EmptyActionHash();
    error UnknownRequest();
    error AlreadyApproved();
    error AlreadyExecuted();

    modifier onlyAdmin() {
        if (!isAdmin[msg.sender]) revert NotAdmin();
        _;
    }

    constructor(address[ADMIN_COUNT] memory admins) {
        for (uint256 i = 0; i < ADMIN_COUNT; i++) {
            address admin = admins[i];
            if (admin == address(0)) revert ZeroAddress();
            if (isAdmin[admin]) revert DuplicateAdmin();
            isAdmin[admin] = true;
        }
    }

    /// @notice Kritik islem icin onay bekleyen bir talep acar (UC05)
    function submitRequest(ActionType actionType, bytes32 actionHash)
        external
        onlyAdmin
        returns (uint256 id)
    {
        if (actionHash == bytes32(0)) revert EmptyActionHash();

        id = transactions.length;
        transactions.push(Transaction(actionType, actionHash, msg.sender, 0, false));

        emit RequestSubmitted(id, actionType, actionHash, msg.sender);
    }

    /// @notice Bir talebi onaylar. 3. onayda talep otomatik olarak "onaylandi" olur (UC06, UC07)
    function approve(uint256 id) external onlyAdmin {
        if (id >= transactions.length) revert UnknownRequest();

        Transaction storage t = transactions[id];
        if (t.executed) revert AlreadyExecuted();
        if (hasApproved[id][msg.sender]) revert AlreadyApproved();

        hasApproved[id][msg.sender] = true;
        t.approvalCount += 1;
        emit RequestApproved(id, msg.sender, t.approvalCount);

        if (t.approvalCount >= REQUIRED_APPROVALS) {
            t.executed = true;
            emit RequestExecuted(id, t.actionType, t.actionHash);
        }
    }

    function getTransaction(uint256 id) external view returns (Transaction memory) {
        if (id >= transactions.length) revert UnknownRequest();
        return transactions[id];
    }

    function transactionCount() external view returns (uint256) {
        return transactions.length;
    }
}
