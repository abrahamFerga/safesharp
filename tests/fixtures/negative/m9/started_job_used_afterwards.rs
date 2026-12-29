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
    let worker = thread::spawn(move || job.run());
    println!("{}", job.numbers[0]);
    worker.join().unwrap();
}
