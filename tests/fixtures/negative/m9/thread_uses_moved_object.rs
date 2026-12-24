fn main() {
    let text = vec![0; 2];
    let other = text;
    std::thread::scope(|s| {
        s.spawn(|| println!("{}", text.len()));
    });
    println!("{}", other.len());
}
