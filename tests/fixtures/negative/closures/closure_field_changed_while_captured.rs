struct Counter {
    n: i32,
}

impl Counter {
    fn run(&mut self) {
        let mut f = || self.n += 1;
        self.n = 5;
        f();
    }
}

fn main() {
    Counter { n: 0 }.run();
}
