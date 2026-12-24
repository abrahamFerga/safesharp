struct Counter {
    count: i32,
}

impl Counter {
    fn run(&self, shared: &i32) {
        self.count += *shared;
    }
}

fn main() {
    let counter = Counter { count: 0 };
    let step = 1;
    std::thread::scope(|s| {
        for _ in 0..4 {
            s.spawn(|| counter.run(&step));
        }
    });
    println!("{}", counter.count);
}
