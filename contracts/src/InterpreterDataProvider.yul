// Packed big-endian (sizes in bytes):
//   In:  [distance:1] ([account:20][prefetch:1][slot:32]) × requests
//   Out: per request, [value:32] × (1 + distance), then [tag:4][code?] if prefetch is set.
// Only the first value supplies a code address (low 20 bytes).
// Signed tag: >0 = code length, 0 = empty, -1 = overridden, -2/-3/... = first/second/... inline code in this batch.
object "InterpreterDataProvider" {
    code {
        let size := datasize("runtime")
        datacopy(0, dataoffset("runtime"), size)
        return(0, size)
    }
    object "runtime" {
        code {
            if mod(sub(calldatasize(), 1), 53) { revert(0, 0) }
            let count := add(1, byte(0, calldataload(0)))
            let size := mul(count, 32)
            // Two code hash buckets per request keep the table at most half full.
            let capacity := add(1, mul(2, div(calldatasize(), 53)))
            let start := mul(capacity, 36)
            let out := start
            let nextRef := not(1)

            for { let pos := 1 } lt(pos, calldatasize()) { pos := add(pos, 53) } {
                let header := calldataload(pos)
                let account := shr(96, header)
                let prefetch := byte(20, header)
                let slot := calldataload(add(pos, 21))

                // IQuerierDelegate.Query, reusing the call buffer for the storage words.
                mstore(out, shl(224, 0xea41597b))
                let ptr := add(out, 4)
                for { let i := 0 } lt(i, count) { i := add(i, 1) } {
                    mstore8(ptr, 0x1f) // ReadStorage
                    mstore(add(ptr, 1), add(slot, i))
                    ptr := add(ptr, 33)
                }
                if iszero(staticcall(gas(), account, out, sub(ptr, out), out, size)) { revert(0, 0) }
                if iszero(eq(returndatasize(), size)) { revert(0, 0) }
                let first := out
                out := add(out, size)
                if iszero(prefetch) { continue }

                let target := and(mload(first), sub(shl(160, 1), 1))
                let tag := codeTag(target, account, capacity, nextRef)
                mstore(out, shl(224, tag))
                out := add(out, 4)
                if sgt(tag, 0) {
                    nextRef := sub(nextRef, 1)
                    extcodecopy(target, out, 0, tag)
                    out := add(out, tag)
                }
            }
            return(start, sub(out, start))

            // Linear probing. Each bucket holds a reference (4 bytes, zero if unused)
            // followed by the full code hash (32 bytes).
            function codeTag(target, delegate, buckets, newRef) -> tag {
                let hash := extcodehash(target)
                if iszero(hash) { leave }
                let ptr
                for { let index := mod(hash, buckets) } 1 { index := mod(add(index, 1), buckets) } {
                    ptr := mul(index, 36)
                    tag := sar(224, mload(ptr))
                    if iszero(tag) { break }
                    if eq(mload(add(ptr, 4)), hash) { leave }
                }

                tag := extcodesize(target)
                if iszero(tag) { leave }

                // Never cache this helper, the Querier or a WithCaller delegate.
                // Every storage account has the shared delegate runtime.
                if or(eq(target, address()), or(eq(hash, extcodehash(delegate)), eq(hash, extcodehash(caller())))) {
                    tag := not(0)
                    leave
                }
                mstore(ptr, shl(224, newRef))
                mstore(add(ptr, 4), hash)
            }
        }
    }
}
