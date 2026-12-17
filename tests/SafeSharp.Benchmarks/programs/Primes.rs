fn sieve(limit: i32) -> Box<[i32]> {
    let mut composite = vec![0; limit as usize].into_boxed_slice();
    let mut i = 2;
    while i * i < limit {
        if composite[i as usize] == 0 {
            let mut multiple = i * i;
            while multiple < limit {
                composite[multiple as usize] = 1;
                multiple += i;
            }
        }
        i += 1;
    }
    composite
}

fn count_zeros(values: Box<[i32]>, first: usize) -> i32 {
    let mut count = 0;
    let mut i = first;
    while i < values.len() {
        if values[i] == 0 { count += 1; }
        i += 1;
    }
    count
}

fn program() -> i32 {
    if count_zeros(sieve(1000000), 2) == 78498 { 42 } else { 1 }
}
