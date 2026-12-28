struct Boxed {
    value: i32,
}

impl Boxed {
    fn get(&self) -> i32 {
        self.value
    }
}

fn main() {
    let b = Boxed { value: 0 };
    let f = || b.get();
    let other = b;
    println!("{}", f() + other.get());
}
