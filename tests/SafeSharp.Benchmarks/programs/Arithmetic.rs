fn program() -> i32 {
    let mut state = 1i32;
    let mut sum = 0i32;
    let mut i = 0;
    while i < 10000000 {
        state = state.wrapping_mul(1664525).wrapping_add(1013904223);
        if state > 0 { sum = sum.wrapping_add(state); } else { sum = sum.wrapping_mul(3).wrapping_sub(i); }
        i += 1;
    }
    if sum == 656644010 { 42 } else { 1 }
}
