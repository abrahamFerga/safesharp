struct Boxed {
    value: i32,
}

fn take(b: Boxed) {
    println!("{}", b.value);
}

fn main() {
    let b = Boxed { value: 0 };
    take(b);
    let f = || b.value + 0;
    println!("{}", f());
}
