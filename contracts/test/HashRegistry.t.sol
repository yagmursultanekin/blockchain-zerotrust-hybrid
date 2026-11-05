// SPDX-License-Identifier: MIT
pragma solidity ^0.8.24;

import {Test} from "forge-std/Test.sol";
import {HashRegistry} from "../src/HashRegistry.sol";

contract HashRegistryTest is Test {
    event HashSealed(
        bytes32 indexed recordId,
        bytes32 dataHash,
        uint256 sealedAt,
        address indexed sealedBy
    );

    HashRegistry registry;
    address writer = makeAddr("writer");
    address attacker = makeAddr("attacker");

    bytes32 recordId = keccak256("kayit-1");
    bytes32 hash1 = sha256("veri-1");
    bytes32 hash2 = sha256("veri-2");

    function setUp() public {
        registry = new HashRegistry(writer);
    }

    function test_SealAndVerify() public {
        vm.prank(writer);
        registry.seal(recordId, hash1);

        assertTrue(registry.verify(recordId, hash1));
    }

    function test_VerifyFailsWhenDataTampered() public {
        vm.prank(writer);
        registry.seal(recordId, hash1);

        assertFalse(registry.verify(recordId, hash2));
    }

    function test_VerifyFailsForUnknownRecord() public view {
        assertFalse(registry.verify(recordId, hash1));
    }

    function test_UpdateReplacesHashAndEmitsEvent() public {
        vm.startPrank(writer);
        registry.seal(recordId, hash1);

        vm.expectEmit(true, true, false, true);
        emit HashSealed(recordId, hash2, block.timestamp, writer);
        registry.seal(recordId, hash2);
        vm.stopPrank();

        assertTrue(registry.verify(recordId, hash2));
        assertFalse(registry.verify(recordId, hash1));
    }

    function test_RevertWhen_CallerIsNotWriter() public {
        vm.prank(attacker);
        vm.expectRevert(HashRegistry.NotWriter.selector);
        registry.seal(recordId, hash1);
    }

    function test_RevertWhen_HashIsEmpty() public {
        vm.prank(writer);
        vm.expectRevert(HashRegistry.EmptyHash.selector);
        registry.seal(recordId, bytes32(0));
    }

    function test_RevertWhen_WriterIsZeroAddress() public {
        vm.expectRevert(HashRegistry.ZeroAddress.selector);
        new HashRegistry(address(0));
    }
}
