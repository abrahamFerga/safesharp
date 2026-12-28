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
    for _ in 0..2 {
        thread::spawn(move || job.run()).join().unwrap();
    }
}
