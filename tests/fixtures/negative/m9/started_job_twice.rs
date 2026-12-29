use std::thread;

struct Job {
    numbers: Vec<i32>,
}

impl Job {
    fn new() -> Job {
        Job { numbers: vec![0; 3] }
    }

    fn run(mut self) {
        self.numbers[0] += 1;
    }
}

fn main() {
    let job = Job::new();
    let first = thread::spawn(move || job.run());
    let second = thread::spawn(move || job.run());
    first.join().unwrap();
    second.join().unwrap();
}
