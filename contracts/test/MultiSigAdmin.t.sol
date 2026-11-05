// SPDX-License-Identifier: MIT
pragma solidity ^0.8.24;

import {Test} from "forge-std/Test.sol";
import {MultiSigAdmin} from "../src/MultiSigAdmin.sol";

contract MultiSigAdminTest is Test {
    event RequestExecuted(
        uint256 indexed id,
        MultiSigAdmin.ActionType actionType,
        bytes32 actionHash
    );

    MultiSigAdmin multisig;

    address admin1 = makeAddr("admin1");
    address admin2 = makeAddr("admin2");
    address admin3 = makeAddr("admin3");
    address admin4 = makeAddr("admin4");
    address outsider = makeAddr("outsider");

    bytes32 actionHash = sha256("toplu-silme-talebi-1");

    function setUp() public {
        multisig = new MultiSigAdmin([admin1, admin2, admin3, admin4]);
    }

    function _submit() internal returns (uint256 id) {
        vm.prank(admin1);
        id = multisig.submitRequest(MultiSigAdmin.ActionType.BulkDelete, actionHash);
    }

    function test_TwoApprovalsAreNotEnough() public {
        uint256 id = _submit();

        vm.prank(admin1);
        multisig.approve(id);
        vm.prank(admin2);
        multisig.approve(id);

        MultiSigAdmin.Transaction memory t = multisig.getTransaction(id);
        assertEq(t.approvalCount, 2);
        assertFalse(t.executed);
    }

    function test_ThirdApprovalExecutes() public {
        uint256 id = _submit();

        vm.prank(admin1);
        multisig.approve(id);
        vm.prank(admin2);
        multisig.approve(id);

        vm.expectEmit(true, false, false, true);
        emit RequestExecuted(id, MultiSigAdmin.ActionType.BulkDelete, actionHash);
        vm.prank(admin3);
        multisig.approve(id);

        assertTrue(multisig.getTransaction(id).executed);
    }

    function test_WorksWhenOneAdminKeyIsLost() public {
        uint256 id = _submit();

        // admin4 anahtarini kaybetti, kalan 3 yonetici yine de karar verebilir
        vm.prank(admin1);
        multisig.approve(id);
        vm.prank(admin2);
        multisig.approve(id);
        vm.prank(admin3);
        multisig.approve(id);

        assertTrue(multisig.getTransaction(id).executed);
    }

    function test_RevertWhen_SameAdminApprovesTwice() public {
        uint256 id = _submit();

        vm.startPrank(admin1);
        multisig.approve(id);
        vm.expectRevert(MultiSigAdmin.AlreadyApproved.selector);
        multisig.approve(id);
        vm.stopPrank();
    }

    function test_RevertWhen_OutsiderSubmits() public {
        vm.prank(outsider);
        vm.expectRevert(MultiSigAdmin.NotAdmin.selector);
        multisig.submitRequest(MultiSigAdmin.ActionType.BulkDelete, actionHash);
    }

    function test_RevertWhen_OutsiderApproves() public {
        uint256 id = _submit();

        vm.prank(outsider);
        vm.expectRevert(MultiSigAdmin.NotAdmin.selector);
        multisig.approve(id);
    }

    function test_RevertWhen_ApprovingAfterExecution() public {
        uint256 id = _submit();

        vm.prank(admin1);
        multisig.approve(id);
        vm.prank(admin2);
        multisig.approve(id);
        vm.prank(admin3);
        multisig.approve(id);

        vm.prank(admin4);
        vm.expectRevert(MultiSigAdmin.AlreadyExecuted.selector);
        multisig.approve(id);
    }

    function test_RevertWhen_RequestDoesNotExist() public {
        vm.prank(admin1);
        vm.expectRevert(MultiSigAdmin.UnknownRequest.selector);
        multisig.approve(99);
    }

    function test_RevertWhen_ActionHashIsEmpty() public {
        vm.prank(admin1);
        vm.expectRevert(MultiSigAdmin.EmptyActionHash.selector);
        multisig.submitRequest(MultiSigAdmin.ActionType.SchemaChange, bytes32(0));
    }

    function test_RevertWhen_AdminIsZeroAddress() public {
        vm.expectRevert(MultiSigAdmin.ZeroAddress.selector);
        new MultiSigAdmin([admin1, admin2, admin3, address(0)]);
    }

    function test_RevertWhen_AdminIsDuplicated() public {
        vm.expectRevert(MultiSigAdmin.DuplicateAdmin.selector);
        new MultiSigAdmin([admin1, admin2, admin3, admin3]);
    }
}
