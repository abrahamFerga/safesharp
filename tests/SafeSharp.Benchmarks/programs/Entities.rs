fn spread(count: i32, step: i32, limit: i32) -> Box<[i32]> {
    let mut values = vec![0; count as usize].into_boxed_slice();
    let mut value = 0;
    let mut i = 0;
    while i < values.len() {
        values[i] = value;
        value += step;
        while value > limit { value = value - 2 * limit - 1; }
        i += 1;
    }
    values
}

fn advance(position: &mut i32, velocity: &mut i32, wall: &i32) {
    *position += *velocity;
    if *position > *wall { *position = 2 * *wall - *position; *velocity = -*velocity; }
    if *position < -*wall { *position = -2 * *wall - *position; *velocity = -*velocity; }
}

fn checksum(values: Box<[i32]>, seed: i32) -> i32 {
    let mut sum = seed;
    let mut i = 0;
    while i < values.len() {
        sum = sum.wrapping_mul(31).wrapping_add(values[i]);
        i += 1;
    }
    sum
}

fn program() -> i32 {
    let count = 10000;
    let wall = 100000;
    let mut positions = spread(count, 7919, wall);
    let mut velocities = spread(count, 37, 500);
    let mut step = 0;
    while step < 1000 {
        let mut i = 0;
        while i < count {
            advance(&mut positions[i as usize], &mut velocities[i as usize], &wall);
            i += 1;
        }
        step += 1;
    }
    let sum = checksum(velocities, checksum(positions, 17));
    if sum == 172077018 { 42 } else { 1 }
}
