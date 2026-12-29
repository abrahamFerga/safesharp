struct Boxed {
    value: i32,
}

fn take(b: Boxed) {
    println!("{}", b.value);
}

fn main() {
    let b = Boxed { value: 0 };
    let f = || b.value + 0;
    take(b);
    println!("{}", f());
}
