struct Work {
    numbers: Vec<i32>,
}

fn keep(numbers: Vec<i32>) -> usize {
    numbers.len()
}

fn run(shared: &Work) {
    let _ = keep(shared.numbers);
}

fn main() {
    let work = Work { numbers: vec![0; 3] };
    std::thread::scope(|s| {
        s.spawn(|| run(&work));
        s.spawn(|| run(&work));
    });
}
