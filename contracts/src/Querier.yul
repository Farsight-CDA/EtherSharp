object "Querier" {
    code {
        let size := datasize("runtime")
        datacopy(0, dataoffset("runtime"), size)
        return(0, size)
    }
    object "runtime" {
        code {
            // Querier bytecode origin.
            // Raw markers are build-time metadata. Never execute this template directly.

            let inputOffset := 0
            let outputOffset := 0

            for {} lt(inputOffset, calldatasize()) {} {
                let opCode := byte(0, calldataload(inputOffset))
                inputOffset := add(inputOffset, 1)

                // Call
                // Opcodes 0-3: bit 0 measures gas used, bit 1 limits the forwarded gas.
                verbatim_0i_0o(hex"012345678900")
                if lt(opCode, 4) {
                    let length := shr(232, calldataload(inputOffset))
                    let to := shr(96, calldataload(add(inputOffset, 3)))
                    let value := calldataload(add(inputOffset, 23))
                    let gasLimit := not(0)

                    inputOffset := add(inputOffset, 55)
                    if and(opCode, 2) {
                        gasLimit := shr(192, calldataload(inputOffset))
                        inputOffset := add(inputOffset, 8)
                    }
                    calldatacopy(outputOffset, inputOffset, length)
                    inputOffset := add(inputOffset, length)

                    {
                        let available := sub(gas(), 50000)
                        if lt(gasLimit, available) { available := gasLimit }
                        let gasBefore := gas()
                        let success := call(
                            available,
                            to,
                            value,
                            outputOffset,
                            length,
                            0,
                            0
                        )
                        let gasUsed := mul(and(opCode, 1), sub(gasBefore, gas()))

                        mstore(
                            outputOffset,
                            or(
                                shl(248, success),
                                or(shl(224, returndatasize()), shl(160, gasUsed))
                            )
                        )
                    }
                    let resultHeaderLength := add(4, shl(3, and(opCode, 1)))
                    returndatacopy(add(outputOffset, resultHeaderLength), 0, returndatasize())
                    outputOffset := add(outputOffset, add(resultHeaderLength, returndatasize()))
                    continue
                }
                verbatim_0i_0o(hex"012345678900")

                // Isolate
                verbatim_0i_0o(hex"012345678907")
                if eq(opCode, 7) {
                    let length := shr(232, calldataload(inputOffset))
                    let value := calldataload(add(inputOffset, 3))

                    inputOffset := add(inputOffset, 35)
                    let selectorLength := shl(2, iszero(eq(extcodesize(address()), codesize())))
                    mstore(outputOffset, shl(224, 0xea41597b))
                    calldatacopy(add(outputOffset, selectorLength), inputOffset, length)
                    inputOffset := add(inputOffset, length)

                    let success := call(
                        sub(gas(), 50000),
                        address(),
                        value,
                        outputOffset,
                        add(length, selectorLength),
                        0,
                        0
                    )
                    mstore(outputOffset, shl(224, returndatasize()))
                    mstore8(outputOffset, success)
                    returndatacopy(add(outputOffset, 4), 0, returndatasize())
                    outputOffset := add(outputOffset, add(4, returndatasize()))
                    continue
                }
                verbatim_0i_0o(hex"012345678907")

                // PartialRange
                verbatim_0i_0o(hex"012345678904")
                if eq(opCode, 4) {
                    let header := calldataload(inputOffset)
                    // Includes CALL overhead, coordination, and finalization.
                    let reserve := add(and(shr(200, header), 0xffffffff), 50000)
                    let memoryLimit := and(shr(168, header), 0xffffffff)
                    let inputEnd := add(add(inputOffset, 11), shr(232, header))
                    inputOffset := add(inputOffset, 11)
                    let outputStart := outputOffset
                    outputOffset := add(outputOffset, 3)

                    for {} lt(inputOffset, inputEnd) {} {
                        let length := shr(232, calldataload(inputOffset))

                        // Price input copying before expanding memory. The explicit ceiling
                        // also bounds memory on chains whose memory limit is independent of gas.
                        {
                            let end := add(outputOffset, add(length, 32))
                            if gt(end, memoryLimit) { break }
                            let cost := mul(shr(5, add(length, 31)), 3)
                            if gt(end, msize()) {
                                let words := shr(5, add(end, 31))
                                let previousWords := shr(5, msize())
                                cost := add(cost, sub(
                                    add(mul(words, 3), shr(9, mul(words, words))),
                                    add(mul(previousWords, 3), shr(9, mul(previousWords, previousWords)))
                                ))
                            }
                            if iszero(gt(gas(), add(reserve, cost))) { break }
                        }
                        calldatacopy(outputOffset, add(inputOffset, 55), length)

                        // Reserve gas explicitly rather than relying on an EIP-150 cap.
                        {
                            let available := gas()
                            if iszero(gt(available, reserve)) { break }
                            let success := call(
                                sub(available, reserve),
                                shr(96, calldataload(add(inputOffset, 3))),
                                calldataload(add(inputOffset, 23)),
                                outputOffset,
                                length,
                                0,
                                0
                            )
                            if iszero(success) { break }
                        }

                        // A successful call may still return more data than we can afford.
                        // Do not copy any of it until the complete result fits every budget.
                        {
                            let size := returndatasize()
                            let end := add(outputOffset, add(3, size))
                            if gt(end, memoryLimit) { break }
                            let cost := mul(shr(5, add(size, 31)), 3)
                            if gt(end, msize()) {
                                let words := shr(5, add(end, 31))
                                let previousWords := shr(5, msize())
                                cost := add(cost, sub(
                                    add(mul(words, 3), shr(9, mul(words, words))),
                                    add(mul(previousWords, 3), shr(9, mul(previousWords, previousWords)))
                                ))
                            }
                            if iszero(gt(gas(), add(reserve, cost))) { break }
                            mstore8(outputOffset, shr(16, size))
                            mstore8(add(outputOffset, 1), shr(8, size))
                            mstore8(add(outputOffset, 2), size)
                            returndatacopy(add(outputOffset, 3), 0, size)
                            outputOffset := end
                        }
                        inputOffset := add(inputOffset, add(55, length))
                    }

                    let resultsLength := sub(outputOffset, add(outputStart, 3))
                    mstore8(outputStart, shr(16, resultsLength))
                    mstore8(add(outputStart, 1), shr(8, resultsLength))
                    mstore8(add(outputStart, 2), resultsLength)
                    inputOffset := inputEnd
                    continue
                }
                verbatim_0i_0o(hex"012345678904")

                // FlashCall
                // Calls flash code that DeployFlashCode deployed at create2(address(), 0, initCodeHash).
                verbatim_0i_0o(hex"012345678905")
                if eq(opCode, 5) {
                    let length := shr(232, calldataload(inputOffset))
                    mstore(outputOffset, or(shl(160, 0xff), address()))
                    mstore(add(outputOffset, 32), 0)
                    mstore(add(outputOffset, 64), calldataload(add(inputOffset, 35)))
                    let target := keccak256(add(outputOffset, 11), 85)
                    calldatacopy(outputOffset, add(inputOffset, 67), length)
                    // CALL uses only the destination's low 160 bits.
                    let success := call(
                        sub(gas(), 50000),
                        target,
                        calldataload(add(inputOffset, 3)),
                        outputOffset,
                        length,
                        0,
                        0
                    )
                    mstore(outputOffset, shl(224, returndatasize()))
                    mstore8(outputOffset, success)
                    returndatacopy(add(outputOffset, 4), 0, returndatasize())
                    outputOffset := add(outputOffset, add(4, returndatasize()))
                    inputOffset := add(inputOffset, add(67, length))
                    continue
                }
                verbatim_0i_0o(hex"012345678905")

                // DeployFlashCode
                // Precedes all other operations, so no rollback can remove the deployment.
                verbatim_0i_0o(hex"012345678906")
                if eq(opCode, 6) {
                    let length := shr(240, calldataload(inputOffset))
                    calldatacopy(outputOffset, add(inputOffset, 2), length)
                    if iszero(create2(0, outputOffset, length, 0)) {
                        revert(0, 0)
                    }
                    inputOffset := add(inputOffset, add(2, length))
                    continue
                }
                verbatim_0i_0o(hex"012345678906")

                // GetCode
                verbatim_0i_0o(hex"01234567890a")
                if eq(opCode, 10) {
                    let to := shr(96, calldataload(inputOffset))
                    inputOffset := add(inputOffset, 20)
                    let codeSize := extcodesize(to)
                    mstore(outputOffset, shl(232, codeSize))
                    extcodecopy(to, add(outputOffset, 3), 0, codeSize)
                    outputOffset := add(outputOffset, add(3, codeSize))
                    continue
                }
                verbatim_0i_0o(hex"01234567890a")

                // GetCodeHash
                verbatim_0i_0o(hex"01234567890b")
                if eq(opCode, 11) {
                    let to := shr(96, calldataload(inputOffset))
                    inputOffset := add(inputOffset, 20)
                    mstore(outputOffset, extcodehash(to))
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"01234567890b")

                // HasCode
                verbatim_0i_0o(hex"01234567890c")
                if eq(opCode, 12) {
                    inputOffset := add(inputOffset, 20)
                    mstore8(
                        outputOffset,
                        gt(extcodesize(shr(96, calldataload(sub(inputOffset, 20)))), 0)
                    )
                    outputOffset := add(outputOffset, 1)
                    continue
                }
                verbatim_0i_0o(hex"01234567890c")

                // GetChainId
                verbatim_0i_0o(hex"012345678914")
                if eq(opCode, 20) {
                    mstore(outputOffset, shl(192, chainid()))
                    outputOffset := add(outputOffset, 8)
                    continue
                }
                verbatim_0i_0o(hex"012345678914")

                // GetBlockNumber
                verbatim_0i_0o(hex"012345678915")
                if eq(opCode, 21) {
                    mstore(outputOffset, shl(192, number()))
                    outputOffset := add(outputOffset, 8)
                    continue
                }
                verbatim_0i_0o(hex"012345678915")

                // GetBlockTimestamp
                verbatim_0i_0o(hex"012345678916")
                if eq(opCode, 22) {
                    mstore(outputOffset, shl(192, timestamp()))
                    outputOffset := add(outputOffset, 8)
                    continue
                }
                verbatim_0i_0o(hex"012345678916")

                // GetBlockGasLimit
                verbatim_0i_0o(hex"012345678917")
                if eq(opCode, 23) {
                    mstore(outputOffset, shl(192, gaslimit()))
                    outputOffset := add(outputOffset, 8)
                    continue
                }
                verbatim_0i_0o(hex"012345678917")

                // GetBlockGasPrice
                verbatim_0i_0o(hex"012345678918")
                if eq(opCode, 24) {
                    mstore(outputOffset, gasprice())
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"012345678918")

                // GetBlockBaseFee
                verbatim_0i_0o(hex"012345678919")
                if eq(opCode, 25) {
                    mstore(outputOffset, basefee())
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"012345678919")

                // GetBalance
                verbatim_0i_0o(hex"01234567891e")
                if eq(opCode, 30) {
                    let to := shr(96, calldataload(inputOffset))
                    inputOffset := add(inputOffset, 20)
                    mstore(outputOffset, balance(to))
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"01234567891e")

                // ReadStorage
                verbatim_0i_0o(hex"01234567891f")
                if eq(opCode, 31) {
                    let slot := calldataload(inputOffset)
                    inputOffset := add(inputOffset, 32)
                    mstore(outputOffset, sload(slot))
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"01234567891f")

                // GetNonce
                verbatim_0i_0o(hex"012345678920")
                if eq(opCode, 32) {
                    mstore(outputOffset, shl(96, address()))
                    mstore(add(outputOffset, 20), shl(96, create(0, 0, 0)))
                    outputOffset := add(outputOffset, 40)
                    continue
                }
                verbatim_0i_0o(hex"012345678920")

                // ReadStorageBatch (interpreter only, once per eth_call).
                // In:  [distance:1][read count:4] ([account:20][prefetch:1][slot:32])*
                // Out: [length:4] then 1 + distance words per read, followed by
                // [tag:4][code?] for prefetched reads. Only the first word supplies an address.
                verbatim_0i_0o(hex"012345678921")
                if eq(opCode, 33) {
                    let size := mul(32, add(1, byte(0, calldataload(inputOffset))))
                    // This operation runs last. Budget for the delegate and code lookup per
                    // remaining read, plus a cold SLOAD and output per slot (including forward slots).
                    let gasPerRead := add(7000, mul(3000, shr(5, size)))
                    let end := add(add(inputOffset, 5), mul(53, shr(224, calldataload(add(inputOffset, 1)))))
                    inputOffset := add(inputOffset, 5)
                    let start := outputOffset
                    outputOffset := add(outputOffset, 4)
                    let nextRef := not(1)

                    for {} lt(inputOffset, end) { inputOffset := add(inputOffset, 53) } {
                        let header := calldataload(inputOffset)
                        let account := shr(96, header)
                        {
                            // IQuerierDelegate.Query, reusing the call buffer for the storage words.
                            let slot := calldataload(add(inputOffset, 21))
                            mstore(outputOffset, shl(224, 0xea41597b))
                            let ptr := add(outputOffset, 4)
                            for { let i := 0 } lt(i, size) { i := add(i, 32) } {
                                mstore8(ptr, 31) // ReadStorage
                                mstore(add(ptr, 1), add(slot, shr(5, i)))
                                ptr := add(ptr, 33)
                            }
                            if iszero(staticcall(gas(), account, outputOffset, sub(ptr, outputOffset), outputOffset, size)) { revert(0, 0) }
                            if iszero(eq(returndatasize(), size)) { revert(0, 0) }
                        }
                        outputOffset := add(outputOffset, size)
                        if iszero(byte(20, header)) { continue }

                        let target := mload(sub(outputOffset, size))
                        let tag := extcodesize(target)
                        if tag {
                            let hash := extcodehash(target)
                            // TLOAD / TSTORE live only in this removable region of the London template.
                            let ref := verbatim_1i_1o(hex"5c", hash)
                            if ref { tag := ref }
                            // -1 skips overridden delegates and both copies of the Querier.
                            if or(eq(hash, extcodehash(account)), eq(hash, extcodehash(address()))) { tag := not(0) }
                            if sgt(tag, 0) {
                                // Allow the last speculative copy to eat into the 5M cushion.
                                // Only assign references to runtimes actually emitted.
                                let remaining := div(sub(end, add(inputOffset, 53)), 53)
                                switch gt(gas(), add(5000000, mul(remaining, gasPerRead)))
                                case 0 { tag := not(0) }
                                default {
                                    // -2, -3, ... refer to the first, second, ... inline runtime.
                                    verbatim_2i_0o(hex"5d", hash, nextRef)
                                    nextRef := sub(nextRef, 1)
                                }
                            }
                        }
                        mstore(outputOffset, shl(224, tag))
                        outputOffset := add(outputOffset, 4)
                        if sgt(tag, 0) {
                            extcodecopy(target, outputOffset, 0, tag)
                            outputOffset := add(outputOffset, tag)
                        }
                    }
                    let length := sub(outputOffset, add(start, 4))
                    mstore8(start, shr(24, length))
                    mstore8(add(start, 1), shr(16, length))
                    mstore8(add(start, 2), shr(8, length))
                    mstore8(add(start, 3), length)
                    continue
                }
                verbatim_0i_0o(hex"012345678921")

                // GetRemainingGas
                verbatim_0i_0o(hex"012345678928")
                if eq(opCode, 40) {
                    mstore(outputOffset, gas())
                    outputOffset := add(outputOffset, 32)
                    continue
                }
                verbatim_0i_0o(hex"012345678928")

                revert(0, outputOffset)
            }

            return(0, outputOffset)
        }
    }
}
