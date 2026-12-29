struct Counter {
    n: i32,
}

impl Counter {
    fn step(&mut self) {
        self.n += 1;
    }

    fn run(&mut self) {
        let mut f = || self.n += 1;
        self.step();
        f();
    }
}

fn main() {
    Counter { n: 0 }.run();
}
