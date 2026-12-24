fn main() {
    let shared = std::fs::File::open("a").unwrap();
    std::thread::scope(|s| {
        s.spawn(|| println!("{}", shared.metadata().is_ok()));
        s.spawn(|| println!("{}", shared.metadata().is_ok()));
    });
}
