struct Total {
    value: i32,
}

fn main() {
    let total = Total { value: 0 };
    std::thread::scope(|s| {
        for _ in 0..4 {
            let shared = &total;
            s.spawn(move || {
                shared.value += 1;
            });
        }
    });
    println!("{}", total.value);
}
