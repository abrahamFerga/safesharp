fn main() {
    let mut last: &[i32] = &[];
    for x in std::iter::once(1) {
        for number in last {
            println!("{number}");
        }
        let numbers = vec![x];
        last = &numbers;
    }
}
