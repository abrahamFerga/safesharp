fn main() {
    let numbers: Vec<i32> = Vec::new();
    std::thread::scope(|s| {
        for thread in 0..4 {
            let shared = &numbers;
            s.spawn(move || {
                shared.push(thread);
            });
        }
    });
    println!("{}", numbers.len());
}
