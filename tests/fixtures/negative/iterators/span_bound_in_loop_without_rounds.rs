fn main() {
    let mut numbers = [1, 2];
    let mut found: &[i32] = &[];
    for x in std::iter::empty::<usize>() {
        found = &numbers[x..];
    }
    numbers[0] = 5;
    println!("{}", found[0]);
}
