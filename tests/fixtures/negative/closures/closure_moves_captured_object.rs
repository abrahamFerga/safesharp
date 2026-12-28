struct Boxed {
    value: i32,
}

fn take(b: Boxed) {
    println!("{}", b.value);
}

fn twice(f: impl Fn()) {
    f();
    f();
}

fn main() {
    let b = Boxed { value: 0 };
    twice(|| take(b));
}
