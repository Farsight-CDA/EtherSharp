object "InterpreterDataProvider" {
    code {
        let size := datasize("runtime")
        datacopy(0, dataoffset("runtime"), size)
        return(0, size)
    }
    object "runtime" {
        code {
            // A call-local address set also works on chains without transient storage.
            // Each storage operation takes 33 bytes, so this keeps the table at most half full.
            let capacity := add(1, div(calldatasize(), 16))
            let start := mul(add(capacity, 1), 32)
            let out := start

            // Group: account (20), slot count (4), prefetch count (4), delegate query.
            // The first slots in each group are the ones eligible for code prefetch.
            for { let pos := 0 } lt(pos, calldatasize()) {} {
                let header := calldataload(pos)
                let account := shr(96, header)
                let count := and(shr(64, header), 0xffffffff)
                let prefetch := and(shr(32, header), 0xffffffff)
                let size := add(4, mul(count, 33))
                pos := add(pos, 28)
                if or(gt(prefetch, count), gt(add(pos, size), calldatasize())) { revert(0, 0) }

                // Reuse the call input buffer for the returned storage words.
                calldatacopy(out, pos, size)
                pos := add(pos, size)
                let resultSize := mul(count, 32)
                if iszero(staticcall(gas(), account, out, size, out, resultSize)) { revert(0, 0) }
                if iszero(eq(returndatasize(), resultSize)) { revert(0, 0) }
                let slot := out
                let last := add(slot, mul(prefetch, 32))
                out := add(out, resultSize)

                // Follow the words with a length-prefixed code entry per requested prefetch.
                // 0xffffffff means omitted; zero means the account really has empty code.
                for {} lt(slot, last) { slot := add(slot, 32) } {
                    let target := and(mload(slot), sub(shl(160, 1), 1))
                    if skipCode(target, capacity) {
                        mstore(out, not(0))
                        out := add(out, 4)
                        continue
                    }
                    let length := extcodesize(target)
                    mstore(out, shl(224, length))
                    out := add(out, 4)
                    extcodecopy(target, out, 0, length)
                    out := add(out, length)
                }
            }
            return(start, sub(out, start))

            function skipCode(target, buckets) -> skip {
                // Linear probing. Store address + 1 so the zero address is representable.
                let key := add(target, 1)
                mstore(0, key)
                let index := mod(keccak256(0, 32), buckets)
                for {} 1 { index := mod(add(index, 1), buckets) } {
                    let ptr := mul(add(index, 1), 32)
                    let entry := mload(ptr)
                    if iszero(entry) {
                        mstore(ptr, key)
                        break
                    }
                    if eq(entry, key) {
                        skip := 1
                        leave
                    }
                }

                // All WithCaller accounts use the same delegate as the first group.
                // Never cache that override, either copy of the Querier, or this helper.
                let hash := extcodehash(target)
                let delegate := shr(96, calldataload(0))
                skip := or(eq(target, address()), or(eq(hash, extcodehash(delegate)), eq(hash, extcodehash(caller()))))
            }
        }
    }
}
