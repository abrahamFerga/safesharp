struct Boxed {
    value: i32,
}

fn run(mut f: impl FnMut()) {
    f();
}

fn main() {
    let mut list = vec![Boxed { value: 0 }];
    let first = &list[0];
    run(|| list.clear());
    println!("{}", first.value);
}
