struct Boxed {
    value: i32,
}

fn main() {
    let mut list = vec![Boxed { value: 0 }];
    let mut clear = || list.clear();
    for b in &list {
        clear();
        println!("{}", b.value);
    }
}
