struct Total { sum: i32, count: i32 }

fn make(length: i32, seed: i32) -> Box<[i32]> {
    let mut values = vec![0; length as usize].into_boxed_slice();
    let mut i = 0;
    while i < values.len() {
        values[i] = seed.wrapping_add(i as i32);
        i += 1;
    }
    values
}

fn add(values: Box<[i32]>) -> Box<Total> {
    let mut total = Box::new(Total { sum: 0, count: 0 });
    let mut i = 0;
    while i < values.len() {
        total.sum = total.sum.wrapping_add(values[i]);
        i += 1;
    }
    total.count = values.len() as i32;
    total
}

fn program() -> i32 {
    let mut sum = 0i32;
    let mut length = 1;
    let mut i = 0;
    while i < 200000 {
        let total = add(make(length, i));
        sum = sum.wrapping_mul(31).wrapping_add(total.sum).wrapping_add(total.count);
        length += 5;
        if length > 64 { length -= 64; }
        i += 1;
    }
    if sum == -927254624 { 42 } else { 1 }
}
